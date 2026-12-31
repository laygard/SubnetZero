using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Godot;
using SubnetZero.Core;

namespace SubnetZero.Game;

/// <summary>
/// Puts number plates on vehicles while a map loads. All signs come from one picture (tools/assets/number_plates.py), so a plate is
/// a sheet of a few rectangles and every vehicle costs one more thing to draw.
/// </summary>
internal sealed class NumberPlates
{
    private const string Code = """
        shader_type spatial;
        uniform sampler2D albedo_picture : source_color, filter_linear_mipmap_anisotropic;
        uniform sampler2D normal_picture : hint_normal, filter_linear_mipmap_anisotropic;
        uniform sampler2D stains : filter_linear_mipmap, repeat_enable;
        const vec3 DIRT = vec3(0.115, 0.090, 0.062);
        const vec3 SOOT = vec3(0.020, 0.017, 0.015);

        void fragment() {
            // UV2 counts meters on the plate. Red: dirt, green: fire, blue: from the lower edge to the upper one.
            vec3 color = texture(albedo_picture, UV).rgb;
            // The picture goes from 0.62 to 1.
            float spots = (1.0 - texture(stains, UV2 * 1.7).r) * 2.6;
            float fine = (1.0 - texture(stains, UV2 * 7.3 + 0.37).r) * 2.6;
            float dirt = COLOR.r * clamp(0.12 + (1.0 - COLOR.b) * 0.45 + (spots - 0.5) * 0.6 + (fine - 0.5) * 0.5, 0.0, 1.0);
            float burnt = COLOR.g * clamp(0.88 + (spots - 0.5) * 0.7 + (fine - 0.5) * 0.4, 0.55, 0.97);
            color = mix(mix(color, DIRT, dirt), SOOT + vec3(0.10, 0.045, 0.02) * COLOR.g * fine, burnt);
            ALBEDO = color;
            ROUGHNESS = mix(0.55, 0.92, max(dirt, burnt));
            METALLIC = 0.0;
            // More would hide the signs whenever the sun stands behind the player.
            SPECULAR = 0.3;
            NORMAL_MAP = texture(normal_picture, UV).rgb;
        }
        """;

    /// <summary>For <see cref="ShaderPrograms"/>.</summary>
    public static IEnumerable<string> Programs => [Code];

    /// <summary>In millimeters: the frame with its round corners, and how far a plate stands out from the vehicle.</summary>
    private const float Frame = 7, Depth = 9;

    private const float SignHigh = 83, SmallSign = 49f / 75f;
    private static readonly int[] m_Years = [26, 26, 27, 27, 28], m_Months = [2, 5, 8, 11];

    private readonly Dictionary<string, Rect2> m_Cells = [];
    private readonly ShaderMaterial m_Material;
    private readonly float m_PointsPerMillimeter;
    private readonly float m_Size;

    private NumberPlates(string places, Texture2D albedo, Texture2D? normal, Texture2D stains)
    {
        using JsonDocument document = JsonDocument.Parse(places);
        m_Size = document.RootElement.GetProperty("size").GetSingle();
        m_PointsPerMillimeter = document.RootElement.GetProperty("pointsPerMillimeter").GetSingle();
        foreach (JsonProperty cell in document.RootElement.GetProperty("cells").EnumerateObject())
        {
            float[] values = [.. cell.Value.EnumerateArray().Select(value => value.GetSingle())];
            m_Cells[cell.Name] = new Rect2(values[0], values[1], values[2], values[3]);
        }

        m_Material = new ShaderMaterial { ResourceName = "number_plate", Shader = ShaderPrograms.Get(Code) };
        m_Material.SetShaderParameter("albedo_picture", albedo);
        m_Material.SetShaderParameter("normal_picture", normal ?? new Texture2D());
        m_Material.SetShaderParameter("stains", stains);
    }

    /// <summary>Null if the pictures are missing. Then vehicles simply have no plates.</summary>
    public static NumberPlates? Create(string? places, Texture2D? albedo, Texture2D? normal, Texture2D stains)
    {
        try
        {
            return places is null || albedo is null ? null : new NumberPlates(places, albedo, normal, stains);
        }
        catch (Exception exception) when (exception is JsonException or KeyNotFoundException or InvalidOperationException or IndexOutOfRangeException)
        {
            GD.PushWarning($"plates.json: {exception.Message}");
            return null;
        }
    }

    /// <summary>All plates of one vehicle as one model, in the directions of the vehicle.</summary>
    /// <param name="number">Also decides about dirt and the year on the sticker.</param>
    public MeshInstance3D Build(IReadOnlyList<PlateInfo> plates, LicensePlate number)
    {
        int luck = number.ToString().Aggregate(17, (sum, sign) => ((sum * 31) + sign) & 0xFFFFFF);
        var sheet = new Sheet(this);
        foreach (PlateInfo plate in plates)
        {
            // Read from the front: right is -X there, because the vehicle looks towards -Z.
            Basis turn = new Basis(Vector3.Up, plate.Rear ? 0 : Mathf.Pi) * new Basis(Vector3.Right, -Mathf.DegToRad(plate.Tilt)) * new Basis(Vector3.Back, -Mathf.DegToRad(plate.Roll));
            Vector2 size = plate.Form switch { PlateKind.Long => new(520, 110), PlateKind.Small => new(255, 130), _ => new(180, 200) };
            sheet.Begin(new Transform3D(turn, new Vector3(plate.Position[0], plate.Position[1], plate.Position[2])), size,
                new Color(0.25f + (luck % 97 / 97f * 0.5f), plate.Burnt ? 1 : 0, 0), luck % 13 / 3f);
            string due = $"due_{m_Years[luck % m_Years.Length]}_{m_Months[luck / 7 % m_Months.Length]}";
            Write(sheet, plate, size, number, plate.Rear ? due : null);
        }

        return new MeshInstance3D
        {
            Name = "NumberPlates",
            Mesh = sheet.Finish(m_Material),
            // The shadow of the vehicle is enough.
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            GIMode = GeometryInstance3D.GIModeEnum.Disabled,
        };
    }

    private void Write(Sheet sheet, PlateInfo plate, Vector2 size, LicensePlate number, string? due)
    {
        float width = size.X - (2 * Frame), height = size.Y - (2 * Frame);
        Part seal = Of("seal"), blue = Of("euro");
        // Rear plates carry the inspection above the seal. Without it the seal stays in its place.
        Part[] stickers = due is null ? [seal] : [Of(due), seal];
        switch (plate.Form)
        {
            case PlateKind.Long:
                // The narrow signs only where the wide ones do not fit.
                List<Part[]> parts = [];
                float free = -1;
                foreach (string font in new[] { "m", "e" })
                {
                    parts = [Signs(font, number.District), Signs(font, number.Letters), Signs(font, number.Digits)];
                    // Blue field, 45 mm for the stickers and at least 4 mm in the four gaps around them, 16 mm between letters and digits
                    free = width - blue.Wide - seal.Wide - parts.Sum(Wide) - 16 - 16;
                    if (free >= 0)
                    {
                        break;
                    }
                }

                float gap = Mathf.Min(free / 5, 14), rest = (free - (gap * 4)) / 2;
                sheet.Row(height, [blue, new Part(rest + 4), .. parts[0], new Part(gap + 4)]);
                sheet.Stack(height, seal.Wide, stickers);
                sheet.Row(height, [new Part(gap + 4), .. parts[1], new Part((gap * 2) + 16), .. parts[2]]);
                sheet.EndLine(height);
                break;

            case PlateKind.Small:
                float line = height / 2;
                Part small = blue.Times(0.62f);
                sheet.Row(line, [small, new Part(8), .. Signs("m", number.District, SmallSign), new Part(12)]);
                foreach (Part sticker in stickers)
                {
                    sheet.Row(line, sticker, new Part(5));
                }

                sheet.EndLine(line);
                Centered(line, [.. Signs("m", number.Letters, SmallSign), new Part(12), .. Signs("m", number.Digits, SmallSign)]);
                break;

            default:
                const float Upper = 85, Lower = SignHigh * SmallSign;
                sheet.Row(Upper, [blue.Times(0.93f), new Part((width - (blue.Wide * 0.93f) - Wide(Signs("m", number.District))) / 2), .. Signs("m", number.District)]);
                sheet.EndLine(Upper);
                float middle = height - Upper - Lower;
                Part[] both = due is null ? [seal] : [Of(due), new Part(38), seal];
                Centered(middle, both);
                Centered(Lower, [.. Signs("m", number.Letters, SmallSign), new Part(9), .. Signs("m", number.Digits, SmallSign)]);
                break;
        }

        void Centered(float high, Part[] row)
        {
            sheet.Row(high, [new Part(Mathf.Max(0, (width - Wide(row)) / 2)), .. row]);
            sheet.EndLine(high);
        }

        static float Wide(Part[] row) => row.Sum(part => part.Wide);
    }

    private Part[] Signs(string font, string text, float scale = 1) => [.. text.Select(sign => Of($"{font}_{sign}").Times(scale))];

    private Part Of(string name)
    {
        Rect2 cell = m_Cells[name];
        return new Part(cell.Size.X / m_PointsPerMillimeter, cell.Size.Y / m_PointsPerMillimeter, cell);
    }

    /// <summary>A sign or, without a picture, white space. In millimeters.</summary>
    private readonly record struct Part(float Wide, float High = 0, Rect2? Cell = null)
    {
        public Part Times(float scale) => this with { Wide = Wide * scale, High = High * scale };
    }

    /// <summary>Collects rectangles that lie next to each other and never on each other, so nothing flickers in the distance.</summary>
    private sealed class Sheet(NumberPlates owner)
    {
        private readonly List<Vector3> m_Points = [], m_Normals = [];
        private readonly List<Vector2> m_Places = [], m_Meters = [];
        private readonly List<Color> m_Colors = [];
        private readonly List<float> m_Tangents = [];
        private readonly List<int> m_Indices = [];
        private Transform3D m_Turn;
        private Vector2 m_Plate;
        private Color m_Look;
        private float m_Shift, m_X, m_Y;

        /// <summary>Frame, corners and the edge all around. What follows is written inside, from the upper left corner.</summary>
        public void Begin(Transform3D turn, Vector2 size, Color look, float shift)
        {
            (m_Turn, m_Plate, m_Look, m_Shift) = (turn, size, look, shift);
            (m_X, m_Y) = (Frame, Frame);
            Rect2 cell = owner.m_Cells["frame"];
            float third = cell.Size.X / 3;
            float[] across = [0, Frame, size.X - Frame, size.X], down = [0, Frame, size.Y - Frame, size.Y];
            for (int i = 0; i < 9; i++)
            {
                (int column, int row) = (i % 3, i / 3);
                var picture = new Rect2(cell.Position + (new Vector2(column, row) * third), new Vector2(third, third));
                var area = new Rect2(across[column], down[row], across[column + 1] - across[column], down[row + 1] - down[row]);
                if (column != 1 && row != 1)
                {
                    Corner(area, picture, new Vector2(column == 0 ? 1 : 0, row == 0 ? 1 : 0));
                }
                else if (i != 4)
                {
                    Quad(area, picture);
                }
            }

            Rim();
        }

        public void Row(float high, params Part[] parts)
        {
            foreach (Part part in parts)
            {
                Stack(high, part.Wide, part.Cell is null ? [] : [part]);
            }
        }

        /// <summary>Signs above each other in the middle of a column, white around them.</summary>
        public void Stack(float high, float wide, Part[] parts)
        {
            if (wide <= 0)
            {
                return;
            }

            float space = Mathf.Max(0, (high - parts.Sum(part => part.High)) / (parts.Length + 1)), y = m_Y;
            foreach (Part part in parts)
            {
                White(new Rect2(m_X, y, wide, space));
                y += space;
                float side = (wide - part.Wide) / 2;
                White(new Rect2(m_X, y, side, part.High));
                Quad(new Rect2(m_X + side, y, part.Wide, part.High), part.Cell!.Value);
                White(new Rect2(m_X + side + part.Wide, y, side, part.High));
                y += part.High;
            }

            White(new Rect2(m_X, y, wide, m_Y + high - y));
            m_X += wide;
        }

        public void EndLine(float high)
        {
            White(new Rect2(m_X, m_Y, m_Plate.X - Frame - m_X, high));
            (m_X, m_Y) = (Frame, m_Y + high);
        }

        private void White(Rect2 area)
        {
            if (area.Size.X > 0.01f && area.Size.Y > 0.01f)
            {
                Quad(area, owner.m_Cells["white"].Grow(-8));
            }
        }

        private void Quad(Rect2 area, Rect2 picture)
        {
            int first = m_Points.Count;
            foreach (Vector2 corner in new Vector2[] { new(0, 0), new(1, 0), new(1, 1), new(0, 1) })
            {
                Point(area.Position + (area.Size * corner), picture.Position + (picture.Size * corner));
            }

            m_Indices.AddRange([first, first + 1, first + 2, first, first + 2, first + 3]);
        }

        /// <param name="middle">Which corner of the area the arc goes around, 0 or 1 in both directions.</param>
        private void Corner(Rect2 area, Rect2 picture, Vector2 middle)
        {
            int first = m_Points.Count;
            Add(middle);
            foreach (Vector2 way in Arc(middle))
            {
                Add(middle + way);
            }

            for (int i = 1; i < 5; i++)
            {
                m_Indices.AddRange([first, first + i, first + i + 1]);
            }

            void Add(Vector2 place) => Point(area.Position + (area.Size * place), picture.Position + (picture.Size * place));
        }

        /// <summary>Five points of a quarter circle, clockwise on the plate.</summary>
        private static IEnumerable<Vector2> Arc(Vector2 middle)
        {
            float start = (middle.X, middle.Y) switch { (1, 1) => 180, (0, 1) => 270, (0, 0) => 0, _ => 90 };
            return Enumerable.Range(0, 5).Select(i => Vector2.FromAngle(Mathf.DegToRad(start + (i * 22.5f))));
        }

        /// <summary>The bent edge from the front back to the vehicle, in the white of the plate.</summary>
        private void Rim()
        {
            List<Vector2> around = [];
            foreach (Vector2 middle in new Vector2[] { new(1, 1), new(0, 1), new(0, 0), new(1, 0) })
            {
                var center = new Vector2(middle.X > 0 ? Frame : m_Plate.X - Frame, middle.Y > 0 ? Frame : m_Plate.Y - Frame);
                around.AddRange(Arc(middle).Select(way => center + (way * Frame)));
            }

            Vector2 white = owner.m_Cells["white"].GetCenter();
            for (int i = 0; i < around.Count; i++)
            {
                (Vector2 from, Vector2 to) = (around[i], around[(i + 1) % around.Count]);
                Vector2 way = (to - from).Normalized();
                var side = new Vector3(way.Y, way.X, 0);
                int first = m_Points.Count;
                Point(from, white, 0, side);
                Point(from, white, Depth, side);
                Point(to, white, Depth, side);
                Point(to, white, 0, side);
                m_Indices.AddRange([first, first + 1, first + 2, first, first + 2, first + 3]);
            }
        }

        /// <param name="place">Millimeters from the upper left corner.</param>
        /// <param name="picture">Points in the picture.</param>
        private void Point(Vector2 place, Vector2 picture, float behind = 0, Vector3? normal = null)
        {
            m_Points.Add(m_Turn * (new Vector3(place.X - (m_Plate.X / 2), (m_Plate.Y / 2) - place.Y, -behind) / 1000));
            m_Normals.Add(m_Turn.Basis * (normal ?? Vector3.Back));
            Vector3 right = m_Turn.Basis * (normal is null ? Vector3.Right : Vector3.Back);
            m_Tangents.AddRange([right.X, right.Y, right.Z, 1]);
            m_Places.Add(picture / owner.m_Size);
            m_Meters.Add((place / 1000) + new Vector2(m_Shift, m_Shift * 0.7f));
            m_Colors.Add(m_Look with { B = 1 - (place.Y / m_Plate.Y) });
        }

        public ArrayMesh Finish(Material material)
        {
            var arrays = new Godot.Collections.Array();
            arrays.Resize((int)Mesh.ArrayType.Max);
            arrays[(int)Mesh.ArrayType.Vertex] = m_Points.ToArray();
            arrays[(int)Mesh.ArrayType.Normal] = m_Normals.ToArray();
            arrays[(int)Mesh.ArrayType.Tangent] = m_Tangents.ToArray();
            arrays[(int)Mesh.ArrayType.Color] = m_Colors.ToArray();
            arrays[(int)Mesh.ArrayType.TexUV] = m_Places.ToArray();
            arrays[(int)Mesh.ArrayType.TexUV2] = m_Meters.ToArray();
            arrays[(int)Mesh.ArrayType.Index] = m_Indices.ToArray();
            var mesh = new ArrayMesh();
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
            mesh.SurfaceSetMaterial(0, material);
            return mesh;
        }
    }
}
