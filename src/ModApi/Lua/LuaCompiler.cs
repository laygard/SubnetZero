using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;

namespace SubnetZero.ModApi.Lua;

/// <summary>Translates Lua source into a tree of C# delegates.</summary>
internal sealed class LuaCompiler
{
    private static readonly object?[] m_Nothing = [];

    private static readonly Dictionary<string, (int Left, int Right)> m_Priority = new()
    {
        ["or"] = (1, 1),
        ["and"] = (2, 2),
        ["<"] = (3, 3),
        [">"] = (3, 3),
        ["<="] = (3, 3),
        [">="] = (3, 3),
        ["~="] = (3, 3),
        ["=="] = (3, 3),
        [".."] = (5, 4),
        ["+"] = (6, 6),
        ["-"] = (6, 6),
        ["*"] = (7, 7),
        ["/"] = (7, 7),
        ["//"] = (7, 7),
        ["%"] = (7, 7),
        ["^"] = (10, 9),
    };

    private const int UnaryPriority = 8;
    private const int MaxNesting = 120;

    private readonly LuaState m_State;
    private readonly List<Token> m_Tokens;
    private readonly string m_Chunk;
    private FunctionScope m_Function;
    private int m_Position;
    private int m_Nesting;

    private LuaCompiler(LuaState state, string source, string chunk)
    {
        m_State = state;
        m_Chunk = chunk;
        m_Tokens = LuaLexer.Read(source, chunk);
        m_Function = new FunctionScope(null) { HasVarargs = true };
    }

    private delegate object? Expression(Frame frame);

    private delegate object?[] MultiExpression(Frame frame);

    private delegate Signal Statement(Frame frame);

    private enum Signal
    {
        Next,
        Break,
        Return,
        Goto,
    }

    private Token Current => m_Tokens[m_Position];

    public static LuaFunction Compile(LuaState state, string source, string chunk)
    {
        var compiler = new LuaCompiler(state, source, chunk);
        Statement body = compiler.ParseBlock();
        if (compiler.Current.Kind != TokenKind.End)
        {
            throw compiler.Unexpected();
        }

        return compiler.CreateFunction(chunk, compiler.m_Function, body, 0)(new Frame([], [], m_Nothing));
    }

    // ---------- Statements ----------

    private Statement ParseBlock()
    {
        Enter();
        m_Function.OpenBlock();
        var statements = new List<Statement>();
        var labels = new Dictionary<string, int>();
        while (!IsBlockEnd())
        {
            if (Accept("::"))
            {
                string label = ExpectName();
                Expect("::");
                if (!labels.TryAdd(label, statements.Count))
                {
                    throw Error($"label '{label}' already defined");
                }

                continue;
            }

            if (Accept("return"))
            {
                statements.Add(ParseReturn());
                break;
            }

            if (!Accept(";"))
            {
                statements.Add(ParseStatement());
            }
        }

        m_Function.CloseBlock();
        m_Nesting--;
        Statement[] code = [.. statements];
        if (labels.Count == 0)
        {
            return frame =>
            {
                foreach (Statement statement in code)
                {
                    Signal signal = statement(frame);
                    if (signal != Signal.Next)
                    {
                        return signal;
                    }
                }

                return Signal.Next;
            };
        }

        return frame =>
        {
            for (int i = 0; i < code.Length; i++)
            {
                Signal signal = code[i](frame);
                if (signal == Signal.Goto && labels.TryGetValue(frame.Label!, out int target))
                {
                    m_State.Step();
                    i = target - 1;
                    continue;
                }

                if (signal != Signal.Next)
                {
                    return signal;
                }
            }

            return Signal.Next;
        };
    }

    private Statement ParseStatement()
    {
        int line = Current.Line;
        Statement statement = ParseStatementBody();
        return frame =>
        {
            m_State.Line = line;
            m_State.Step();
            return statement(frame);
        };
    }

    private Statement ParseStatementBody()
    {
        if (Accept("if"))
        {
            return ParseIf();
        }

        if (Accept("while"))
        {
            Expression condition = ParseExpression();
            Expect("do");
            Statement body = ParseBlock();
            Expect("end");
            return frame => Loop(frame, () => LuaConvert.IsTrue(condition(frame)), body);
        }

        if (Accept("do"))
        {
            Statement body = ParseBlock();
            Expect("end");
            return body;
        }

        if (Accept("for"))
        {
            return ParseFor();
        }

        if (Accept("repeat"))
        {
            return ParseRepeat();
        }

        if (Accept("function"))
        {
            return ParseFunctionStatement();
        }

        if (Accept("local"))
        {
            return Accept("function") ? ParseLocalFunction() : ParseLocal();
        }

        if (Accept("break"))
        {
            return _ => Signal.Break;
        }

        if (Accept("goto"))
        {
            string label = ExpectName();
            return frame =>
            {
                frame.Label = label;
                return Signal.Goto;
            };
        }

        return ParseAssignmentOrCall();
    }

    private Signal Loop(Frame frame, Func<bool> condition, Statement body)
    {
        while (condition())
        {
            m_State.Step();
            Signal signal = body(frame);
            if (signal == Signal.Break)
            {
                break;
            }

            if (signal != Signal.Next)
            {
                return signal;
            }
        }

        return Signal.Next;
    }

    private Statement ParseReturn()
    {
        int line = Current.Line;
        MultiExpression values = IsBlockEnd() || Current.Text == ";" ? _ => m_Nothing : ParseExpressionList();
        Accept(";");
        if (!IsBlockEnd())
        {
            throw Unexpected();
        }

        return frame =>
        {
            m_State.Line = line;
            m_State.Step();
            frame.Result = values(frame);
            return Signal.Return;
        };
    }

    private Statement ParseIf()
    {
        var branches = new List<(Expression Condition, Statement Body)>();
        Statement? otherwise = null;
        do
        {
            Expression condition = ParseExpression();
            Expect("then");
            branches.Add((condition, ParseBlock()));
        }
        while (Accept("elseif"));

        if (Accept("else"))
        {
            otherwise = ParseBlock();
        }

        Expect("end");
        return frame =>
        {
            foreach ((Expression condition, Statement body) in branches)
            {
                if (LuaConvert.IsTrue(condition(frame)))
                {
                    return body(frame);
                }
            }

            return otherwise?.Invoke(frame) ?? Signal.Next;
        };
    }

    private Statement ParseRepeat()
    {
        // The condition can see the locals of the body, so both share one block.
        m_Function.OpenBlock();
        Statement body = ParseBlockInOpenScope();
        Expect("until");
        Expression condition = ParseExpression();
        m_Function.CloseBlock();
        return frame =>
        {
            while (true)
            {
                m_State.Step();
                Signal signal = body(frame);
                if (signal == Signal.Break)
                {
                    return Signal.Next;
                }

                if (signal != Signal.Next)
                {
                    return signal;
                }

                if (LuaConvert.IsTrue(condition(frame)))
                {
                    return Signal.Next;
                }
            }
        };
    }

    private Statement ParseBlockInOpenScope()
    {
        Enter();
        var statements = new List<Statement>();
        while (!IsBlockEnd())
        {
            if (Accept("return"))
            {
                statements.Add(ParseReturn());
                break;
            }

            if (!Accept(";"))
            {
                statements.Add(ParseStatement());
            }
        }

        m_Nesting--;
        return frame =>
        {
            foreach (Statement statement in statements)
            {
                Signal signal = statement(frame);
                if (signal != Signal.Next)
                {
                    return signal;
                }
            }

            return Signal.Next;
        };
    }

    private Statement ParseFor()
    {
        int line = Current.Line;
        var names = new List<string> { ExpectName() };
        if (Accept("="))
        {
            Expression start = ParseExpression();
            Expect(",");
            Expression stop = ParseExpression();
            Expression step = Accept(",") ? ParseExpression() : _ => 1.0;
            Expect("do");
            m_Function.OpenBlock();
            int slot = m_Function.Declare(names[0]);
            Statement body = ParseBlock();
            m_Function.CloseBlock();
            Expect("end");
            return frame => NumericFor(frame, line, start, stop, step, slot, body);
        }

        while (Accept(","))
        {
            names.Add(ExpectName());
        }

        Expect("in");
        MultiExpression iterator = ParseExpressionList();
        Expect("do");
        m_Function.OpenBlock();
        int[] slots = names.Select(m_Function.Declare).ToArray();
        Statement loopBody = ParseBlock();
        m_Function.CloseBlock();
        Expect("end");
        return frame =>
        {
            object?[] control = iterator(frame);
            object? function = At(control, 0);
            object? state = At(control, 1);
            object? key = At(control, 2);
            while (true)
            {
                m_State.Step();
                m_State.Line = line;
                object?[] values = m_State.Call(function, [state, key]);
                key = At(values, 0);
                if (key is null)
                {
                    return Signal.Next;
                }

                for (int i = 0; i < slots.Length; i++)
                {
                    frame.Locals[slots[i]] = new Cell { Value = At(values, i) };
                }

                Signal signal = loopBody(frame);
                if (signal == Signal.Break)
                {
                    return Signal.Next;
                }

                if (signal != Signal.Next)
                {
                    return signal;
                }
            }
        };
    }

    private Signal NumericFor(Frame frame, int line, Expression start, Expression stop, Expression step, int slot, Statement body)
    {
        double? value = LuaConvert.ToNumber(start(frame));
        double? end = LuaConvert.ToNumber(stop(frame));
        double? increment = LuaConvert.ToNumber(step(frame));
        m_State.Line = line;
        if (value is null || end is null || increment is null)
        {
            throw m_State.Error($"'for' {(value is null ? "initial value" : end is null ? "limit" : "step")} must be a number");
        }

        if (increment == 0)
        {
            throw m_State.Error("'for' step is zero");
        }

        for (double i = value.Value; increment > 0 ? i <= end : i >= end; i += increment.Value)
        {
            m_State.Step();
            frame.Locals[slot] = new Cell { Value = i };
            Signal signal = body(frame);
            if (signal == Signal.Break)
            {
                break;
            }

            if (signal != Signal.Next)
            {
                return signal;
            }
        }

        return Signal.Next;
    }

    private Statement ParseLocalFunction()
    {
        string name = ExpectName();
        // Declared first, so the function can call itself.
        int slot = m_Function.Declare(name);
        Func<Frame, LuaFunction> function = ParseFunctionBody(name, isMethod: false);
        return frame =>
        {
            var cell = new Cell();
            frame.Locals[slot] = cell;
            cell.Value = function(frame);
            return Signal.Next;
        };
    }

    private Statement ParseLocal()
    {
        var names = new List<string> { ExpectName() };
        while (Accept(","))
        {
            names.Add(ExpectName());
        }

        MultiExpression values = Accept("=") ? ParseExpressionList() : _ => m_Nothing;
        int[] slots = names.Select(m_Function.Declare).ToArray();
        return frame =>
        {
            object?[] results = values(frame);
            for (int i = 0; i < slots.Length; i++)
            {
                frame.Locals[slots[i]] = new Cell { Value = At(results, i) };
            }

            return Signal.Next;
        };
    }

    private Statement ParseFunctionStatement()
    {
        int line = Current.Line;
        string name = ExpectName();
        Expression target = Variable(name);
        string? last = null;
        bool method = false;
        string full = name;
        while (!method && (Current.Text == "." || Current.Text == ":") && Current.Kind == TokenKind.Symbol)
        {
            method = Current.Text == ":";
            m_Position++;
            if (last is not null)
            {
                target = Field(target, last, line);
            }

            last = ExpectName();
            full = $"{full}.{last}";
        }

        Func<Frame, LuaFunction> function = ParseFunctionBody(full, method);
        if (last is null)
        {
            Action<Frame, object?> assign = VariableAssignment(name);
            return frame =>
            {
                assign(frame, function(frame));
                return Signal.Next;
            };
        }

        return frame =>
        {
            m_State.SetIndex(target(frame), last, function(frame));
            return Signal.Next;
        };
    }

    private Statement ParseAssignmentOrCall()
    {
        int line = Current.Line;
        Suffixed first = ParseSuffixed();
        if (first.Assign is null && first.IsCall)
        {
            return frame =>
            {
                first.Multi!(frame);
                return Signal.Next;
            };
        }

        var targets = new List<Suffixed> { first };
        while (Accept(","))
        {
            targets.Add(ParseSuffixed());
        }

        Expect("=");
        MultiExpression values = ParseExpressionList();
        if (targets.Any(target => target.Assign is null))
        {
            throw LuaLexer.Error(m_Chunk, line, "cannot assign to this expression");
        }

        return frame =>
        {
            // Lua evaluates the right side first, then assigns.
            object?[] results = values(frame);
            m_State.Line = line;
            for (int i = 0; i < targets.Count; i++)
            {
                targets[i].Assign!(frame, At(results, i));
            }

            return Signal.Next;
        };
    }

    // ---------- Expressions ----------

    private MultiExpression ParseExpressionList()
    {
        var list = new List<Expression>();
        MultiExpression? last;
        do
        {
            Expression expression = ParseExpression(0, out last);
            list.Add(expression);
        }
        while (Accept(","));

        Expression[] all = [.. list];
        if (last is null)
        {
            return frame =>
            {
                object?[] values = new object?[all.Length];
                for (int i = 0; i < all.Length; i++)
                {
                    values[i] = all[i](frame);
                }

                return values;
            };
        }

        if (all.Length == 1)
        {
            return last;
        }

        return frame =>
        {
            object?[] head = new object?[all.Length - 1];
            for (int i = 0; i < head.Length; i++)
            {
                head[i] = all[i](frame);
            }

            return [.. head, .. last(frame)];
        };
    }

    private Expression ParseExpression() => ParseExpression(0, out _);

    /// <param name="multi">Set if the expression is a call or "...", which can give several values.</param>
    private Expression ParseExpression(int minimum, out MultiExpression? multi)
    {
        Enter();
        Expression left = ParseUnary(out multi);
        while (Current.Kind == TokenKind.Symbol && m_Priority.TryGetValue(Current.Text, out var priority) && priority.Left > minimum)
        {
            string operation = Current.Text;
            int line = Current.Line;
            m_Position++;
            Expression right = ParseExpression(priority.Right, out _);
            left = Binary(operation, line, left, right);
            multi = null;
        }

        m_Nesting--;
        return left;
    }

    private Expression ParseUnary(out MultiExpression? multi)
    {
        multi = null;
        Token token = Current;
        if (token.Kind == TokenKind.Symbol && token.Text is "not" or "-" or "#")
        {
            m_Position++;
            Expression operand = ParseExpression(UnaryPriority, out _);
            return token.Text switch
            {
                "not" => frame => !LuaConvert.IsTrue(operand(frame)),
                "-" => frame =>
                {
                    object? value = operand(frame);
                    m_State.Line = token.Line;
                    return m_State.Negate(value);
                },
                _ => frame =>
                {
                    object? value = operand(frame);
                    m_State.Line = token.Line;
                    return m_State.LengthOf(value);
                },
            };
        }

        m_Position++;
        switch (token.Kind)
        {
            case TokenKind.Number:
                object number = token.Number;
                return _ => number;
            case TokenKind.Text:
                return _ => token.Text;
            case TokenKind.Symbol:
                switch (token.Text)
                {
                    case "nil":
                        return _ => null;
                    case "true":
                        return _ => true;
                    case "false":
                        return _ => false;
                    case "{":
                        return ParseTable();
                    case "function":
                        Func<Frame, LuaFunction> function = ParseFunctionBody("anonymous", isMethod: false);
                        return frame => function(frame);
                    case "...":
                        if (!m_Function.HasVarargs)
                        {
                            throw Error("cannot use '...' outside a vararg function");
                        }

                        multi = frame => frame.Varargs;
                        return frame => At(frame.Varargs, 0);
                }

                break;
        }

        m_Position--;
        Suffixed suffixed = ParseSuffixed();
        multi = suffixed.IsCall ? suffixed.Multi : null;
        return suffixed.Value;
    }

    private Suffixed ParseSuffixed()
    {
        Suffixed result;
        if (Accept("("))
        {
            Expression inner = ParseExpression();
            Expect(")");
            result = new Suffixed(inner, null, null, false);
        }
        else
        {
            string name = ExpectName();
            result = new Suffixed(Variable(name), VariableAssignment(name), null, false);
        }

        int depth = 0;
        while (true)
        {
            Token token = Current;
            Expression target = result.Value;
            if (++depth > MaxNesting * 2)
            {
                throw Error("expression too long");
            }

            if (token.Kind == TokenKind.Text || (token.Kind == TokenKind.Symbol && token.Text is "(" or "{"))
            {
                MultiExpression arguments = ParseArguments();
                result = CallResult(frame =>
                {
                    object? function = target(frame);
                    object?[] values = arguments(frame);
                    m_State.Line = token.Line;
                    return m_State.Call(function, values);
                });
            }
            else if (token.Kind != TokenKind.Symbol)
            {
                return result;
            }
            else if (Accept("."))
            {
                string field = ExpectName();
                result = Indexed(target, _ => field, token.Line);
            }
            else if (Accept("["))
            {
                Expression key = ParseExpression();
                Expect("]");
                result = Indexed(target, key, token.Line);
            }
            else if (Accept(":"))
            {
                string method = ExpectName();
                MultiExpression arguments = ParseArguments();
                result = CallResult(frame =>
                {
                    object? self = target(frame);
                    m_State.Line = token.Line;
                    object? function = m_State.Index(self, method);
                    if (function is null)
                    {
                        throw m_State.Error($"attempt to call method '{method}' (a nil value)");
                    }

                    object?[] values = [self, .. arguments(frame)];
                    m_State.Line = token.Line;
                    return m_State.Call(function, values);
                });
            }
            else
            {
                return result;
            }
        }
    }

    private MultiExpression ParseArguments()
    {
        Token token = Current;
        if (token.Kind == TokenKind.Text)
        {
            m_Position++;
            return _ => [token.Text];
        }

        if (Accept("{"))
        {
            Expression table = ParseTable();
            return frame => [table(frame)];
        }

        Expect("(");
        if (Accept(")"))
        {
            return _ => m_Nothing;
        }

        MultiExpression arguments = ParseExpressionList();
        Expect(")");
        return arguments;
    }

    private Expression ParseTable()
    {
        Enter();
        int line = Current.Line;
        var fill = new List<Action<Frame, LuaTable>>();
        while (!Accept("}"))
        {
            if (Accept("["))
            {
                Expression key = ParseExpression();
                Expect("]");
                Expect("=");
                Expression value = ParseExpression();
                fill.Add((frame, table) => m_State.SetIndex(table, key(frame), value(frame)));
            }
            else if (Current.Kind == TokenKind.Name && m_Tokens[m_Position + 1] is { Kind: TokenKind.Symbol, Text: "=" })
            {
                string key = ExpectName();
                Expect("=");
                Expression value = ParseExpression();
                fill.Add((frame, table) => table[key] = value(frame));
            }
            else
            {
                Expression value = ParseExpression(0, out MultiExpression? multi);
                bool isLast = Current.Text == "}" || (Current.Text is "," or ";" && m_Tokens[m_Position + 1].Text == "}");
                int position = fill.Count(IsPositional) + 1;
                if (multi is not null && isLast)
                {
                    fill.Add((frame, table) =>
                    {
                        object?[] values = multi(frame);
                        for (int i = 0; i < values.Length; i++)
                        {
                            table[(double)(position + i)] = values[i];
                        }
                    });
                }
                else
                {
                    Action<Frame, LuaTable> add = (frame, table) => table[(double)position] = value(frame);
                    m_Positional.Add(add);
                    fill.Add(add);
                }
            }

            if (!Accept(",") && !Accept(";") && Current.Text != "}")
            {
                throw Unexpected();
            }
        }

        m_Nesting--;
        return frame =>
        {
            m_State.Line = line;
            m_State.Step(1 + fill.Count);
            LuaTable table = m_State.NewTable();
            foreach (Action<Frame, LuaTable> action in fill)
            {
                action(frame, table);
            }

            return table;
        };
    }

    private readonly HashSet<Action<Frame, LuaTable>> m_Positional = [];

    private bool IsPositional(Action<Frame, LuaTable> action) => m_Positional.Contains(action);

    private Func<Frame, LuaFunction> ParseFunctionBody(string name, bool isMethod)
    {
        Enter();
        var scope = new FunctionScope(m_Function);
        m_Function = scope;
        scope.OpenBlock();
        int parameters = 0;
        if (isMethod)
        {
            scope.Declare("self");
            parameters++;
        }

        Expect("(");
        while (!Accept(")"))
        {
            if (Accept("..."))
            {
                scope.HasVarargs = true;
                Expect(")");
                break;
            }

            scope.Declare(ExpectName());
            parameters++;
            if (!Accept(",") && Current.Text != ")")
            {
                throw Unexpected();
            }
        }

        Statement body = ParseBlock();
        Expect("end");
        scope.CloseBlock();
        m_Function = scope.Parent!;
        m_Nesting--;
        return CreateFunction(name, scope, body, parameters);
    }

    private Func<Frame, LuaFunction> CreateFunction(string name, FunctionScope scope, Statement body, int parameters)
    {
        LuaState state = m_State;
        string chunk = m_Chunk;
        return outer =>
        {
            Cell[] captured = new Cell[scope.Captured.Count];
            long bytes = 200;
            for (int i = 0; i < captured.Length; i++)
            {
                (bool fromLocals, int index) = scope.Captured[i];
                captured[i] = fromLocals ? outer.Locals[index] : outer.Captured[index];
                bytes += captured[i].Value is string text ? 64 + (text.Length * 2L) : 64;
            }

            return new LuaFunction(name, arguments =>
            {
                state.Chunk = chunk;
                object?[] varargs = scope.HasVarargs && arguments.Length > parameters ? arguments[parameters..] : m_Nothing;
                var frame = new Frame(new Cell[scope.SlotCount], captured, varargs);
                for (int i = 0; i < parameters; i++)
                {
                    frame.Locals[i] = new Cell { Value = At(arguments, i) };
                }

                Signal signal = body(frame);
                return signal switch
                {
                    Signal.Return => frame.Result,
                    Signal.Goto => throw state.Error($"no visible label '{frame.Label}' for goto"),
                    Signal.Break => throw state.Error("break outside a loop"),
                    _ => m_Nothing,
                };
            }, state.Memory, bytes);
        };
    }

    private Expression Binary(string operation, int line, Expression left, Expression right)
    {
        LuaState state = m_State;
        switch (operation)
        {
            case "and":
                return frame =>
                {
                    object? value = left(frame);
                    return LuaConvert.IsTrue(value) ? right(frame) : value;
                };
            case "or":
                return frame =>
                {
                    object? value = left(frame);
                    return LuaConvert.IsTrue(value) ? value : right(frame);
                };
        }

        Func<object?, object?, object?> compute = operation switch
        {
            "==" => (a, b) => state.AreEqual(a, b),
            "~=" => (a, b) => !state.AreEqual(a, b),
            "<" => (a, b) => state.IsLess(a, b, false),
            "<=" => (a, b) => state.IsLess(a, b, true),
            ">" => (a, b) => state.IsLess(b, a, false),
            ">=" => (a, b) => state.IsLess(b, a, true),
            ".." => state.Concat,
            "+" => (a, b) => a is double x && b is double y ? x + y : state.Arithmetic("+", "__add", a, b),
            "-" => (a, b) => a is double x && b is double y ? x - y : state.Arithmetic("-", "__sub", a, b),
            "*" => (a, b) => a is double x && b is double y ? x * y : state.Arithmetic("*", "__mul", a, b),
            "/" => (a, b) => state.Arithmetic("/", "__div", a, b),
            "%" => (a, b) => state.Arithmetic("%", "__mod", a, b),
            "^" => (a, b) => state.Arithmetic("^", "__pow", a, b),
            _ => (a, b) => state.Arithmetic("//", "__idiv", a, b),
        };
        return frame =>
        {
            object? a = left(frame);
            object? b = right(frame);
            state.Line = line;
            return compute(a, b);
        };
    }

    private Expression Variable(string name)
    {
        (VariableKind kind, int index) = m_Function.Find(name);
        LuaTable globals = m_State.Globals;
        return kind switch
        {
            VariableKind.Local => frame => frame.Locals[index].Value,
            VariableKind.Captured => frame => frame.Captured[index].Value,
            _ => _ => globals[name],
        };
    }

    private Action<Frame, object?> VariableAssignment(string name)
    {
        (VariableKind kind, int index) = m_Function.Find(name);
        LuaTable globals = m_State.Globals;
        return kind switch
        {
            VariableKind.Local => (frame, value) => frame.Locals[index].Value = value,
            VariableKind.Captured => (frame, value) => frame.Captured[index].Value = value,
            _ => (_, value) => globals[name] = value,
        };
    }

    private Expression Field(Expression target, string field, int line) => frame =>
    {
        object? table = target(frame);
        m_State.Line = line;
        return m_State.Index(table, field);
    };

    private Suffixed Indexed(Expression target, Expression key, int line) => new(
        frame =>
        {
            object? table = target(frame);
            object? index = key(frame);
            m_State.Line = line;
            return m_State.Index(table, index);
        },
        (frame, value) =>
        {
            object? table = target(frame);
            object? index = key(frame);
            m_State.Line = line;
            m_State.SetIndex(table, index, value);
        },
        null,
        false);

    private static Suffixed CallResult(MultiExpression call) => new(frame => At(call(frame), 0), null, call, true);

    // ---------- Helpers ----------

    private static object? At(object?[] values, int index) => index < values.Length ? values[index] : null;

    private bool IsBlockEnd() => Current.Kind == TokenKind.End
        || (Current.Kind == TokenKind.Symbol && Current.Text is "end" or "else" or "elseif" or "until");

    private bool Accept(string symbol)
    {
        if (Current.Kind != TokenKind.Symbol || Current.Text != symbol)
        {
            return false;
        }

        m_Position++;
        return true;
    }

    private void Expect(string symbol)
    {
        if (!Accept(symbol))
        {
            throw Error($"'{symbol}' expected near '{Current.Text}'");
        }
    }

    private string ExpectName()
    {
        if (Current.Kind != TokenKind.Name)
        {
            throw Error($"name expected near '{Current.Text}'");
        }

        return m_Tokens[m_Position++].Text;
    }

    private void Enter()
    {
        if (++m_Nesting > MaxNesting)
        {
            throw Error("the code is nested too deeply");
        }

        RuntimeHelpers.EnsureSufficientExecutionStack();
    }

    private LuaException Unexpected() => Error($"unexpected symbol near '{Current.Text}'");

    private LuaException Error(string message) => LuaLexer.Error(m_Chunk, Current.Line, message);

    private enum VariableKind
    {
        Local,
        Captured,
        Global,
    }

    private readonly record struct Suffixed(Expression Value, Action<Frame, object?>? Assign, MultiExpression? Multi, bool IsCall);

    /// <summary>One variable. A separate object, so closures and the surrounding code share it.</summary>
    private sealed class Cell
    {
        public object? Value;
    }

    /// <summary>The variables of one running function call.</summary>
    private sealed class Frame(Cell[] locals, Cell[] captured, object?[] varargs)
    {
        public readonly Cell[] Locals = locals;
        public readonly Cell[] Captured = captured;
        public readonly object?[] Varargs = varargs;
        public object?[] Result = m_Nothing;
        public string? Label;
    }

    /// <summary>Knows during compilation where each variable lives.</summary>
    private sealed class FunctionScope(FunctionScope? parent)
    {
        private readonly List<List<(string Name, int Slot)>> m_Blocks = [];
        private readonly Dictionary<(bool, int), int> m_CapturedIndex = [];

        public FunctionScope? Parent { get; } = parent;
        public bool HasVarargs { get; set; }
        public int SlotCount { get; private set; }
        public List<(bool FromLocals, int Index)> Captured { get; } = [];

        public void OpenBlock() => m_Blocks.Add([]);

        public void CloseBlock() => m_Blocks.RemoveAt(m_Blocks.Count - 1);

        public int Declare(string name)
        {
            m_Blocks[^1].Add((name, SlotCount));
            return SlotCount++;
        }

        public (VariableKind Kind, int Index) Find(string name)
        {
            for (int i = m_Blocks.Count - 1; i >= 0; i--)
            {
                for (int j = m_Blocks[i].Count - 1; j >= 0; j--)
                {
                    if (m_Blocks[i][j].Name == name)
                    {
                        return (VariableKind.Local, m_Blocks[i][j].Slot);
                    }
                }
            }

            if (Parent is null)
            {
                return (VariableKind.Global, 0);
            }

            (VariableKind kind, int index) = Parent.Find(name);
            if (kind == VariableKind.Global)
            {
                return (kind, 0);
            }

            (bool, int) source = (kind == VariableKind.Local, index);
            if (!m_CapturedIndex.TryGetValue(source, out int captured))
            {
                captured = Captured.Count;
                Captured.Add(source);
                m_CapturedIndex[source] = captured;
            }

            return (VariableKind.Captured, captured);
        }
    }
}
