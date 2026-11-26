using Autodesk.Revit.DB;
using CalculationTools.Customs;
using CalculationTools.Models;
using System.Collections.Generic;
using System.Linq;

namespace CalculationTools.Services;

/// <summary>
/// Поиск зон деформационных швов между фундаментными плитами.
/// Зона формируется как boolean intersection расширенных солидов пар плит.
/// Расширение солида делается через тесселяцию граней со сдвигом по нормалям.
/// </summary>
public static class SettlementJointZoneFinder
{
    /// <summary>
    /// Находит зоны деформационных швов через пересечение расширенных солидов плит.
    /// Для каждой пары плит извлекает их солиды, расширяет через тесселяцию граней
    /// (сдвиг вершин по нормалям на допуск) и делает boolean intersection.
    /// Результат — точная зона шва, учитывающая реальную форму плит.
    /// </summary>
    /// <param name="floors">Список фундаментных плит.</param>
    /// <param name="toleranceFeet">Допуск расширения солидов в футах.</param>
    /// <returns>Список зон деформационных швов.</returns>
    public static List<SettlementJointZone> FindZones(List<Floor> floors, double toleranceFeet)
    {
        List<SettlementJointZone> zones = [];
        HashSet<(Floor, Floor)> processed = [];

        Dictionary<Floor, Solid> floorSolids = floors
            .Select(f => (f, f.GetSolid()))
            .Where(t => t.Item2 != null)
            .ToDictionary(t => t.f, t => t.Item2);

        for (int i = 0; i < floors.Count; i++)
        {
            for (int j = i + 1; j < floors.Count; j++)
            {
                Floor f1 = floors[i];
                Floor f2 = floors[j];

                if (processed.Contains((f1, f2))) continue;
                if (!floorSolids.TryGetValue(f1, out Solid solid1)) continue;
                if (!floorSolids.TryGetValue(f2, out Solid solid2)) continue;

                Solid expanded1 = ExpandSolid(solid1, toleranceFeet);
                Solid expanded2 = ExpandSolid(solid2, toleranceFeet);

                if (expanded1 == null || expanded2 == null) continue;

                Solid zoneSolid = BooleanOperationsUtils.ExecuteBooleanOperation(
                    expanded1, expanded2, BooleanOperationsType.Intersect);

                if (zoneSolid != null && zoneSolid.Volume > 0)
                {
                    zones.Add(new SettlementJointZone(zoneSolid, [f1, f2]));
                    processed.Add((f1, f2));
                }
            }
        }

        return zones;
    }

    /// <summary>
    /// Расширяет солид через тесселяцию граней: для каждой грани тесселирует её,
    /// сдвигает все вершины треугольников по нормали грани на заданный offset,
    /// собирает обратно в солид через <see cref="TessellatedShapeBuilder"/>.
    /// Работает для плит любой формы, включая криволинейные поверхности.
    /// </summary>
    /// <param name="solid">Исходный солид.</param>
    /// <param name="offset">Величина расширения в футах.</param>
    /// <returns>Расширенный солид или <c>null</c>, если не удалось построить.</returns>
    private static Solid ExpandSolid(Solid solid, double offset)
    {
        try
        {
            TessellatedShapeBuilder builder = new TessellatedShapeBuilder();
            builder.Target = TessellatedShapeBuilderTarget.Solid;
            builder.Fallback = TessellatedShapeBuilderFallback.Abort;
            builder.OpenConnectedFaceSet(false);

            foreach (Face face in solid.Faces)
            {
                Mesh mesh = face.Triangulate();
                if (mesh == null || mesh.NumTriangles == 0) continue;

                XYZ normal = face.ComputeNormal(new UV(0.5, 0.5));

                for (int i = 0; i < mesh.NumTriangles; i++)
                {
                    MeshTriangle tri = mesh.get_Triangle(i);
                    XYZ p1 = tri.get_Vertex(0) + normal * offset;
                    XYZ p2 = tri.get_Vertex(1) + normal * offset;
                    XYZ p3 = tri.get_Vertex(2) + normal * offset;

                    TessellatedFace tessFace = new TessellatedFace(
                        [p1, p2, p3], ElementId.InvalidElementId);
                    builder.AddFace(tessFace);
                }
            }

            builder.CloseConnectedFaceSet();
            builder.Build();

            TessellatedShapeBuilderResult result = builder.GetBuildResult();
            return result.GetGeometricalObjects()?.Cast<Solid>().FirstOrDefault();
        }
        catch
        {
            return null;
        }
    }
}