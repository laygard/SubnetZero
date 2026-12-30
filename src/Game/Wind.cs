using Godot;

namespace SubnetZero.Game;

/// <summary>
/// The wind over a map and the pressure of explosions, for all shaders that move something. It is only a picture: collision and server
/// know nothing of it, so everything moves so little or so briefly that nobody can hide behind it.
/// </summary>
public static class Wind
{
    /// <summary>Without this line a shader knows no explosions, see <see cref="LampCasters"/>.</summary>
    public const string Blasts = "#define BLASTS\n";

    /// <summary>How many explosions are felt at once.</summary>
    private const int Most = 4;

    /// <summary>After this time everything is calm again.</summary>
    public const float Seconds = 4;

    /// <summary>Slower than in reality, so that one sees it running over the map.</summary>
    public const float MetersPerSecond = 90;

    /// <summary>The pressure is felt further away than the fire hurts.</summary>
    private const float ReachPerRadius = 2.4f;

    /// <summary>
    /// Goes to the start of a shader. "wind" is the direction in x and z and the strength in z, "blast_wind" the push at a place: its direction
    /// is away from the explosion, its length 1 right beside it and 0 at the end of its reach. It swings back a few times.
    /// </summary>
    public const string Code = Blasts + """
        global uniform vec4 wind;
        global uniform vec4 blast_1;
        global uniform vec4 blast_2;
        global uniform vec4 blast_3;
        global uniform vec4 blast_4;
        global uniform vec4 blast_reach;

        vec3 one_blast(vec3 place, vec4 blast, float reach) {
            vec3 way = place - blast.xyz;
            float far = length(way);
            float since = blast.w - far / 90.0;
            if (since <= 0.0 || far >= reach) {
                return vec3(0.0);
            }
            float power = pow(1.0 - far / reach, 1.4);
            return way / max(far, 0.2) * power * smoothstep(0.0, 0.09, since) * exp(-1.5 * since) * cos(max(since - 0.12, 0.0) * 6.0);
        }

        vec3 blast_wind(vec3 place) {
            vec3 push = vec3(0.0);
        #ifdef BLASTS
            // Most of the time there is none at all.
            if (blast_reach.x + blast_reach.y + blast_reach.z + blast_reach.w > 0.0) {
                push = one_blast(place, blast_1, blast_reach.x) + one_blast(place, blast_2, blast_reach.y)
                    + one_blast(place, blast_3, blast_reach.z) + one_blast(place, blast_4, blast_reach.w);
            }
        #endif
            return push;
        }

        // A direction in the world as one of the model.
        vec3 to_model(vec3 way, mat4 model) {
            return (way * mat3(model)) / max(dot(model[0].xyz, model[0].xyz), 0.0001);
        }

        """;

    private static readonly StringName m_Name = "wind";
    private static readonly StringName m_ReachName = "blast_reach";
    private static readonly StringName[] m_Names = ["blast_1", "blast_2", "blast_3", "blast_4"];
    private static readonly (Vector3 Place, float Reach, float Age)[] m_Felt = new (Vector3, float, float)[Most];
    private static int m_Next;

    /// <summary>From where the wind blows is the same on every map, a bit across all streets.</summary>
    private static readonly Vector2 m_Direction = new Vector2(0.86f, 0.51f).Normalized();

    public static float ReachOf(float radius) => radius * ReachPerRadius;

    /// <param name="level">0 for none, 1 for less, 2 for all of it.</param>
    public static void SetLevel(int level) => RenderingServer.GlobalShaderParameterSet(m_Name, new Vector4(m_Direction.X, m_Direction.Y, level * 0.5f, 0));

    public static void Explode(Vector3 place, float radius)
    {
        m_Felt[m_Next] = (place, ReachOf(radius), 0);
        m_Next = (m_Next + 1) % Most;
        Send();
    }

    public static void Step(float seconds)
    {
        bool any = false;
        for (int i = 0; i < Most; i++)
        {
            if (m_Felt[i].Reach > 0)
            {
                any = true;
                m_Felt[i].Age += seconds;
                if (m_Felt[i].Age > Seconds)
                {
                    m_Felt[i].Reach = 0;
                }
            }
        }

        if (any)
        {
            Send();
        }
    }

    /// <summary>For a new map or a new round.</summary>
    public static void Calm()
    {
        System.Array.Clear(m_Felt);
        Send();
    }

    private static void Send()
    {
        for (int i = 0; i < Most; i++)
        {
            (Vector3 place, _, float age) = m_Felt[i];
            RenderingServer.GlobalShaderParameterSet(m_Names[i], new Vector4(place.X, place.Y, place.Z, age));
        }

        RenderingServer.GlobalShaderParameterSet(m_ReachName, new Vector4(m_Felt[0].Reach, m_Felt[1].Reach, m_Felt[2].Reach, m_Felt[3].Reach));
    }
}
