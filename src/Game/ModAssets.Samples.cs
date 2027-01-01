using System.Collections.Generic;
using System.Linq;
using Godot;
using SubnetZero.Core;
using SubnetZero.ModApi;

namespace SubnetZero.Game;

public sealed partial class ModAssets
{
    /// <summary>One of each kind of look that the parts of a broken thing keep, such as leaves.</summary>
    public IEnumerable<Material> ClearLooks() => m_Parts.Values.SelectMany(parts => parts).Select(part => part.Look).OfType<StandardMaterial3D>()
        .Where(look => !DamagedSurface.Knows(look)).DistinctBy(ShaderPrograms.KindOf);

    /// <summary>
    /// Everything that only appears in the middle of a match, dressed as it will be then: figures, arms and weapons, the latter two also
    /// with what <see cref="CloseUp"/> changes. Only what was loaded already, so this reads no file.
    /// </summary>
    public IEnumerable<Node3D> Samples()
    {
        foreach (CharacterInfo character in content.Characters)
        {
            foreach (string figure in character.Looks.Select(look => look.Model).Prepend(character.Model).Where(IsLoaded).Distinct())
            {
                if (CreateModel(figure) is Node3D model)
                {
                    DressFigure(model, character.TeamMaterials, stands: true);
                    yield return model;
                }
            }

            foreach (string arms in character.Looks.Select(look => look.Arms).Prepend(character.Arms).OfType<string>().Where(IsLoaded).Distinct())
            {
                if (CreateModel(arms) is Node3D model)
                {
                    DressFigure(model, character.TeamMaterials, stands: false);
                    yield return model;
                    yield return Near(model);
                }
            }
        }

        foreach (string weapon in content.Weapons.All.SelectMany(weapon => new[] { weapon.Model, weapon.Projectile?.Model }).OfType<string>().Where(IsLoaded).Distinct())
        {
            if (CreateModel(weapon) is Node3D model)
            {
                yield return model;
                yield return Near(model);
            }
        }

        foreach (Weapon shield in content.Weapons.All.Where(weapon => weapon.Shield is not null && IsLoaded(weapon.Model)))
        {
            yield return ShieldModel.CreateSample(this, shield);
        }

        // Damage has one program each for things and for vehicles, but it takes one more for every way in which a shape sends its corners.
        using var plain = new StandardMaterial3D();
        HashSet<(Mesh.ArrayFormat, bool)> formats = [];
        foreach (DecorInfo type in content.Decor.Where(type => IsLoaded(type.Model)))
        {
            bool isVehicle = WheelInfo.Of(type).Count > 0;
            foreach (MeshInstance3D part in FindAll<MeshInstance3D>(m_Models[type.Model!]!))
            {
                if (part.Mesh is ArrayMesh shape && Enumerable.Range(0, shape.GetSurfaceCount()).Count(index => formats.Add((shape.SurfaceGetFormat(index), isVehicle))) > 0)
                {
                    var damaged = new MeshInstance3D { Mesh = shape };
                    for (int i = 0; i < shape.GetSurfaceCount(); i++)
                    {
                        damaged.SetSurfaceOverrideMaterial(i, isVehicle ? WreckedSurface.Create(plain, type, Transform3D.Identity, 0)
                            : DamagedSurface.Create(plain, type.Kind, new Godot.Aabb(-Vector3.One, Vector3.One * 2), 0));
                    }

                    yield return damaged;
                }
            }
        }

        bool IsLoaded(string? reference) => reference is not null && m_Models.GetValueOrDefault(reference) is not null;

        static Node3D Near(Node3D model)
        {
            var near = (Node3D)model.Duplicate();
            ForEachSurface(near, (mesh, index, _, _) =>
            {
                if (mesh.GetActiveMaterial(index) is StandardMaterial3D far)
                {
                    mesh.SetSurfaceOverrideMaterial(index, CloseUp.Sharpen(far));
                }
            });
            return near;
        }
    }
}
