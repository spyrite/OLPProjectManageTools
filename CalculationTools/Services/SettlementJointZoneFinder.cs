using Autodesk.Revit.DB;
using CalculationTools.Customs;
using CalculationTools.Models;
using System.Collections.Generic;
using System.Linq;

namespace CalculationTools.Services;

/// <summary>
/// Поиск зон деформационных швов между фундаментными плитами.
/// Зона формируется как boolean intersection частичных оболочек пар плит,
/// построенных только вдоль швовых рёбер (без артефактов на углах периметра).
/// Для одной пары плит может быть несколько прерывистых зон шва.
/// </summary>
public static class SettlementJointZoneFinder
{
    /// <summary>
    /// Находит зоны деформационных швов. Для каждой пары плит:
    /// 1. Строит расширенный солид каждой плиты через <see cref="FloorExtensions.CreateExpandedSolid"/>.
    /// 2. Определяет связные компоненты швовых рёбер каждой плиты
    ///    (попадание середины ребра в расширенный солид соседа).
    /// 3. Для каждой пары компонент строит swept-оболочку и пересекает их —
    ///    получает отдельный солид шва.
    /// </summary>
    /// <param name="floors">Список фундаментных плит.</param>
    /// <param name="toleranceFeet">Допуск/ширина оболочки в футах.</param>
    /// <returns>Список зон деформационных швов (для одной пары плит может быть несколько).</returns>
    public static List<SettlementJointZoneModel> FindZones(List<Floor> floors, double toleranceFeet)
    {
        List<SettlementJointZoneModel> zones = new List<SettlementJointZoneModel>();
        HashSet<(Floor, Floor)> processed = new HashSet<(Floor, Floor)>();

        // Кэшируем расширенные солиды — один CreateExpandedSolid на плиту
        Dictionary<Floor, Solid> expandedSolids = new Dictionary<Floor, Solid>();
        foreach (Floor floor in floors)
        {
            Solid expanded = floor.CreateExpandedSolid(toleranceFeet);
            if (expanded != null)
            {
                expandedSolids[floor] = expanded;
            }
        }

        for (int i = 0; i < floors.Count; i++)
        {
            for (int j = i + 1; j < floors.Count; j++)
            {
                Floor f1 = floors[i];
                Floor f2 = floors[j];

                if (processed.Contains((f1, f2))) continue;
                if (!expandedSolids.TryGetValue(f1, out Solid exp1)) continue;
                if (!expandedSolids.TryGetValue(f2, out Solid exp2)) continue;

                List<List<Curve>> components1 = f1.GetJointPathComponents(exp2);
                List<List<Curve>> components2 = f2.GetJointPathComponents(exp1);

                if (components1.Count == 0 || components2.Count == 0) continue;

                // Для каждой пары компонент строим отдельную зону шва.
                // Boolean intersection сам отфильтрует непересекающиеся пары.
                foreach (List<Curve> comp1 in components1)
                {
                    foreach (List<Curve> comp2 in components2)
                    {
                        Solid shell1 = f1.CreateFloorShell(toleranceFeet, comp1);
                        Solid shell2 = f2.CreateFloorShell(toleranceFeet, comp2);

                        if (shell1 == null || shell2 == null) continue;

                        Solid zoneSolid = BooleanOperationsUtils.ExecuteBooleanOperation(
                            shell1, shell2, BooleanOperationsType.Intersect);

                        if (zoneSolid != null && zoneSolid.Volume > 0)
                        {
                            zones.Add(new SettlementJointZoneModel(zoneSolid, new List<Floor> { f1, f2 }));
                        }
                    }
                }

                processed.Add((f1, f2));
            }
        }

        return zones;
    }
}