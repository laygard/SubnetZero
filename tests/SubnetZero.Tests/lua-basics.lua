-- Runs in the game's interpreter and in the original Lua 5.2. Both must print the same.
print(1, 1.5, -0.25, 1e10, 1e100, 2^53, 10/2, 7 % 3, -7 % 3, 7 % -3, 0x1F, 3 .. "", 1/0, -1/0)
print("a" .. "b" .. 1 .. 2.5, #"hello", not nil, not 0, nil == false, "10" + 5, "3" * "4", -"2")
print(1 < 2, "a" < "b", "Z" < "a", 2 <= 2, 3 ~= 4, "1" == 1)
print(2 ^ 3 ^ 2, -2 ^ 2, (2 + 3) * 4, 1 .. 2 == "12", not 1 == 2, 5 - 3 - 1, "a" .. "b" == "ab" and "yes" or "no")
print(false or nil, nil and 1, false and error("never"), 1 or error("never"))
local a, b, c = (function() return 1, 2, 3 end)()
print(a, b, c, (function() return 1, 2, 3 end)(), ((function() return 1, 2, 3 end)()))
local t = {10, 20, 30, x = 1, ["y z"] = 2, [100] = 3, (function() return 40, 50 end)()}
print(#t, t[1], t[5], t.x, t["y z"], t[100], t[6], t.missing)
t[#t + 1] = 60; t.x = nil; print(#t, t.x)
local sum = 0
for i = 1, 10 do if i % 2 == 0 then sum = sum + i end end
for i = 10, 1, -3 do sum = sum + i end
for i = 1, 0 do sum = -1 end
for i = 0.1, 0.55, 0.1 do sum = sum + i end
print(sum)
local n = 0
while true do n = n + 1 if n > 5 then break end end
repeat local z = n; n = n - 1 until z < 3
print(n)
for i = 1, 3 do for j = 1, 3 do if j == 2 then goto continue end io_out = (io_out or "") .. i .. j .. " " ::continue:: end end
print(io_out)
local fns = {}
for i = 1, 3 do fns[i] = function() i = i + 1 return i end end
print(fns[1](), fns[1](), fns[2](), fns[3]())
local function counter() local c = 0 return function() c = c + 1 return c end, function() return c end end
local inc, get = counter() inc() inc() print(get())
local function fact(n) return n <= 1 and 1 or n * fact(n - 1) end
print(fact(10), fact(20))
local function va(...) local x, y = ... return select("#", ...), x, y, ... end
print(va()) print(va(1)) print(va(1, nil, 3)) print((va(1, 2)))
print(select(2, "a", "b", "c")) print(select(-1, "a", "b", "c"))
local Animal = {} Animal.__index = Animal
function Animal.new(name) return setmetatable({name = name}, Animal) end
function Animal:speak(word) return self.name .. " says " .. word end
local Dog = setmetatable({}, {__index = Animal}) Dog.__index = Dog
local d = setmetatable({name = "Rex"}, Dog)
print(Animal.new("Tom"):speak("miau"), d:speak("wuff"))
local V = {} V.__index = V
V.__add = function(p, q) return setmetatable({x = p.x + q.x}, V) end
V.__eq = function(p, q) return p.x == q.x end
V.__lt = function(p, q) return p.x < q.x end
V.__le = function(p, q) return p.x <= q.x end
V.__tostring = function(p) return "V(" .. p.x .. ")" end
V.__concat = function(p, q) return tostring(p) .. "&" .. tostring(q) end
V.__call = function(self, k) return self.x * k end
V.__len = function() return 42 end
V.__unm = function(p) return setmetatable({x = -p.x}, V) end
local p, q = setmetatable({x = 1}, V), setmetatable({x = 2}, V)
print(tostring(p + q), p == q, p < q, p <= q, p > q, p .. q, p .. "s", p(5), #p, tostring(-p))
local log = {} local proxy = setmetatable({}, {__newindex = function(t, k, v) rawset(t, k, v * 2) end, __index = function(t, k) return k .. "?" end})
proxy.a = 5 print(proxy.a, proxy.b, rawget(proxy, "b"))
print(pcall(function() error("boom") end)) print(pcall(function() error("boom", 0) end)) print(pcall(function() error({code = 7}) end) == false)
print(select(2, pcall(function() error({code = 7}) end)).code) print(pcall(error)) print(pcall(function() return 1, 2 end))
print(select(2, pcall(function() local x = nil; return x.y end)) ~= nil, pcall(function() return 1 + {} end) == false)
print(tostring(nil), tostring(true), tonumber("0x10"), tonumber("  12  "), tonumber("1e2"), tonumber("abc"), tonumber("ff", 16), tonumber("zz", 36), tonumber("8", 8), tonumber(""), tonumber("1 2"))
print(type(nil), type(1), type("x"), type({}), type(print), type(true))
local words = {} for w in string.gmatch("the quick  brown fox", "%a+") do words[#words + 1] = w end print(table.concat(words, ","), #words)
print(("hello world"):find("wor"), ("hello world"):find("o", 6), ("a.b"):find(".", 1, true), ("abc"):find("x"), ("abc"):find("b", -1), ("abc"):find(""), ("abc"):find("", 10))
print(("key = value"):match("^(%w+)%s*=%s*(%w+)$"), ("2024-12-22"):match("(%d+)-(%d+)-(%d+)"), ("abc"):match("()b()"), ("  trim  "):match("^%s*(.-)%s*$") .. "|")
print(("hello"):gsub("l", "L"), ("hello"):gsub("l", "L", 1), ("abc"):gsub("%w", "%0%0"), ("abc"):gsub("", "-"), ("hello world"):gsub("(%w+) (%w+)", "%2 %1"))
print(("$name is $age"):gsub("%$(%w+)", {name = "Tom", age = 5}), ("abc"):gsub("b", function(x) return x:upper() end), ("abc"):gsub("b", function() end))
print(("f(a(b)c)d"):match("%b()"), ("THE (quick) fox"):find("%((%a+)%)"), ("THE (quick) fox"):gsub("%f[%a]%a+", "X"), ("aaa"):match("a-b"), ("x=[[y]]"):match("%[%[(.-)%]%]"))
print(("abab"):match("^(ab)%1$"), ("[test]"):match("[%[%]]"), ("a-b_c"):gsub("[^%w]", " "), ("a^b"):match("[b^]"), ("0123"):match("[1-2]+"))
print(("abc"):sub(2), ("abc"):sub(-2), ("abc"):sub(2, 2), ("abc"):sub(0), ("abc"):sub(5), ("abc"):sub(-100, 2), ("abc"):sub(3, 2) == "")
print(("abc"):upper(), ("ABC"):lower(), ("abc"):reverse(), ("ab"):rep(3), ("ab"):rep(0) == "", ("ab"):rep(3, "-"), ("abc"):byte(1, -1), string.char(72, 105), ("x"):byte(5))
print(string.format("%d %5d|%-5d|%05d %+d %s %q %x %X %c %%", 42, 42, 42, 42, 42, "str", "q\"s", 255, 255, 65))
print(string.format("%.2f %5.1f %e %g %g %g %g %10s|%-10s|%.2s", 3.14159, 2.55, 12345.678, 0.1, 1e20, 100, 1e-5, "r", "l", "cut"))
print(string.format("%5s %5.3s|%g %g", true, "abcdef", 123456789, 0.0001))
local list = {5, 2, 8, 1, 9, 3} table.sort(list) print(table.concat(list, " ")) table.sort(list, function(x, y) return x > y end) print(table.concat(list, " "))
local s = {"b", "a", "c"} table.sort(s) print(table.concat(s))
table.insert(list, 7) table.insert(list, 1, 0) print(table.concat(list, " "), table.remove(list), table.remove(list, 1), #list, table.remove({}))
print(table.unpack({1, 2, 3})) print(table.unpack({1, 2, 3}, 2)) print(table.unpack({1, 2, 3}, 2, 3)) print(table.pack(1, nil, 3).n)
print(math.floor(3.7), math.floor(-3.7), math.ceil(3.2), math.abs(-5), math.max(1, 5, 3), math.min(4, 2, 8), math.sqrt(16), math.huge, math.fmod(7, 3), math.fmod(-7, 3), math.modf(3.7))
print(string.format("%.4f %.4f %.4f %.4f", math.sin(1), math.cos(1), math.atan2(1, 2), math.log(10)), math.log(8, 2), math.pi)
local count, total = 0, 0 for k, v in pairs({1, 2, 3, a = 4, b = 5}) do count = count + 1 total = total + v end print(count, total)
for i, v in ipairs({1, 2, nil, 4}) do count = count + v end print(count)
local del = {} for i = 1, 20 do del["k" .. i] = i end for k in pairs(del) do del[k] = nil end print(next(del))
local arr = {1, 2, 3, 4, 5} for k in pairs(arr) do arr[k] = nil end print(next(arr), #arr)
print([[long
string]], [==[with ]] inside]==], 'single\'s', "tab\tnew\\n", "\65\066\x43", "a\z
      b") --[[ block
comment ]] --[==[ another ]] ]==]
do local a = 1 do local a = 2 end print(a) end
local function outer() local v = 1 local function inner() v = v + 1 return v end inner() return inner() end print(outer())
print(#{1, 2, 3, nil}, #{n = 1}, {} == {}, rawequal("a", "a"))
print((" x "):len(), ("%d"):format(3.0), ("a,b,,c"):gsub(",", ";"))
if nil then print("no") elseif 0 then print("zero is true") else print("no") end
local function tail(n) if n == 0 then return "done" end return tail(n - 1) end print(tail(100))
print(next({}), type(next), _VERSION ~= nil)
