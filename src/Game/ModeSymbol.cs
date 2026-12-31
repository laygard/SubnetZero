using System;
using System.Linq;
using Godot;

namespace SubnetZero.Game;

/// <summary>A simple drawing for each mode of the base game, so that the cards can be told apart without reading.</summary>
public static class ModeSymbol
{
    /// <summary>For the modes of mods, and for modes in general.</summary>
    public const string Unknown = "";

    /// <param name="size">Height of the drawing.</param>
    public static void Draw(CanvasItem canvas, string mode, Vector2 middle, float size, Color color)
    {
        // Everything below is in a square from -1 to 1.
        float scale = size / 2;
        float line = Mathf.Max(2.5f, size / 16);
        Vector2 At(float x, float y) => middle + (new Vector2(x, y) * scale);
        void Line(params (float X, float Y)[] points) => canvas.DrawPolyline([.. points.Select(point => At(point.X, point.Y))], color, line, true);
        void Fill(params (float X, float Y)[] points) => canvas.DrawColoredPolygon([.. points.Select(point => At(point.X, point.Y))], color);
        void Dot(float x, float y, float radius) => canvas.DrawCircle(At(x, y), radius * scale, color, true, -1, true);
        void Ring(float x, float y, float radius) => canvas.DrawArc(At(x, y), radius * scale, 0, Mathf.Tau, 40, color, line, true);
        void Person(float x, float high)
        {
            Dot(x, -0.42f * high, 0.26f * high);
            Fill((x - (0.46f * high), 0.8f), (x - (0.36f * high), 0.05f), (x - (0.18f * high), -0.06f), (x + (0.18f * high), -0.06f), (x + (0.36f * high), 0.05f), (x + (0.46f * high), 0.8f));
        }

        void Crosshair(float radius)
        {
            Ring(0, 0, radius);
            Dot(0, 0, 0.09f);
            Line((0, -1), (0, -0.4f));
            Line((0, 1), (0, 0.4f));
            Line((-1, 0), (-0.4f, 0));
            Line((1, 0), (0.4f, 0));
        }

        // One step for each weapon
        void Steps(float x) => Line((x - 0.9f, 0.85f), (x - 0.9f, 0.4f), (x - 0.35f, 0.4f), (x - 0.35f, -0.05f), (x + 0.2f, -0.05f), (x + 0.2f, -0.5f), (x + 0.75f, -0.5f), (x + 0.75f, 0.85f), (x - 0.9f, 0.85f));

        switch (mode)
        {
            case "base:deathmatch":
                Crosshair(0.68f);
                break;
            case "base:team_deathmatch":
                Person(-0.85f, 1);
                Person(0.85f, 1);
                Line((-0.2f, -0.35f), (0.2f, 0.35f));
                Line((0.2f, -0.35f), (-0.2f, 0.35f));
                break;
            case "base:tactical":
                // The charge with its clock
                Line((-1, -0.45f), (1, -0.45f), (1, 0.8f), (-1, 0.8f), (-1, -0.45f));
                Ring(0, 0.17f, 0.4f);
                Line((0, -0.08f), (0, 0.17f), (0.2f, 0.27f));
                Line((-0.6f, -0.45f), (-0.6f, -0.85f), (0.3f, -0.85f), (0.3f, -0.45f));
                Dot(-0.72f, 0.5f, 0.09f);
                Dot(0.72f, 0.5f, 0.09f);
                break;
            case "base:gungame":
                Steps(0);
                Line((-0.75f, -0.1f), (-0.1f, -0.75f));
                Fill((0.1f, -0.95f), (-0.32f, -0.8f), (-0.05f, -0.53f));
                break;
            case "base:team_gungame":
                Steps(0.75f);
                Person(-1.05f, 0.8f);
                Person(-0.45f, 0.8f);
                break;
            case "base:ttt":
                // Somebody of whom only half is known
                Dot(0, -0.42f, 0.3f);
                Fill((-0.6f, 0.85f), (-0.48f, 0.1f), (-0.22f, -0.04f), (0, -0.04f), (0, 0.85f));
                Line((0, -0.04f), (0.22f, -0.04f), (0.48f, 0.1f), (0.6f, 0.85f), (0, 0.85f));
                Line((0.75f, -0.62f), (0.82f, -0.85f), (1.05f, -0.9f), (1.2f, -0.7f), (1.1f, -0.45f), (0.95f, -0.3f), (0.95f, -0.1f));
                Dot(0.95f, 0.15f, 0.08f);
                break;
            case "base:prop_hunt":
                // A crate with eyes
                Line((-0.8f, -0.7f), (0.8f, -0.7f), (0.8f, 0.85f), (-0.8f, 0.85f), (-0.8f, -0.7f));
                Line((-0.8f, 0.3f), (0.8f, 0.3f));
                Line((-0.8f, 0.85f), (-0.25f, 0.3f));
                Line((0.8f, 0.85f), (0.25f, 0.3f));
                Ring(-0.32f, -0.2f, 0.22f);
                Ring(0.32f, -0.2f, 0.22f);
                Dot(-0.26f, -0.18f, 0.09f);
                Dot(0.38f, -0.18f, 0.09f);
                break;
            case "base:king_of_the_hill":
                Fill((-0.9f, 0.45f), (-1, -0.55f), (-0.45f, -0.05f), (0, -0.85f), (0.45f, -0.05f), (1, -0.55f), (0.9f, 0.45f));
                Fill((-0.9f, 0.6f), (0.9f, 0.6f), (0.9f, 0.82f), (-0.9f, 0.82f));
                break;
            case "base:capture_the_flag":
                Line((-0.65f, -0.95f), (-0.65f, 0.95f));
                Fill((-0.6f, -0.9f), (0, -0.75f), (0.85f, -0.9f), (0.65f, -0.4f), (0.85f, 0.1f), (0, 0.22f), (-0.6f, 0.08f));
                break;
            case "base:infection":
                // Three claws around a ring, like the sign for infectious things
                for (int i = 0; i < 3; i++)
                {
                    float angle = (i * Mathf.Tau / 3) - (Mathf.Pi / 2);
                    canvas.DrawArc(At(Mathf.Cos(angle) * 0.5f, 0.12f + (Mathf.Sin(angle) * 0.5f)), 0.46f * scale, angle + 0.5f, angle + Mathf.Tau - 0.5f, 32, color, line * 1.7f, true);
                }

                Ring(0, 0.12f, 0.42f);
                Dot(0, 0.12f, 0.12f);
                break;
            case "base:duel":
                // A small tree with its winner
                foreach (int side in new[] { -1, 1 })
                {
                    Line((side * 1.1f, -0.75f), (side * 0.6f, -0.75f), (side * 0.6f, 0.15f), (side * 1.1f, 0.15f));
                    Line((side * 0.6f, -0.3f), (0, -0.3f));
                    Dot(side * 1.1f, -0.75f, 0.14f);
                    Dot(side * 1.1f, 0.15f, 0.14f);
                }

                Line((0, -0.3f), (0, 0.45f));
                Dot(0, 0.65f, 0.24f);
                break;
            case "base:waves":
                // A shield, and what comes towards it from both sides
                Line((0, -0.9f), (0.55f, -0.65f), (0.55f, 0.1f), (0.35f, 0.55f), (0, 0.9f), (-0.35f, 0.55f), (-0.55f, 0.1f), (-0.55f, -0.65f), (0, -0.9f));
                Fill((0, -0.6f), (0.3f, -0.45f), (0.3f, 0.08f), (0.18f, 0.36f), (0, 0.55f), (-0.18f, 0.36f), (-0.3f, 0.08f), (-0.3f, -0.45f));
                foreach (int side in new[] { -1, 1 })
                {
                    Line((side * 1.0f, -0.35f), (side * 0.75f, 0), (side * 1.0f, 0.35f));
                    Line((side * 1.35f, -0.35f), (side * 1.1f, 0), (side * 1.35f, 0.35f));
                }

                break;
            case "base:range":
                Ring(0, 0, 0.95f);
                Ring(0, 0, 0.58f);
                Dot(0, 0, 0.24f);
                break;
            default:
                Person(-0.95f, 0.8f);
                Person(0.95f, 0.8f);
                Person(0, 1);
                break;
        }
    }
}
