using Autodesk.Revit.DB;
using CalculationTools.Models;
using System;
using System.Collections.Generic;
using System.Linq;

namespace CalculationTools.Customs;

/// <summary>
/// Расширения для <see cref="Element"/>: извлечение геометрии граней и солидов.
/// </summary>
public static class ElementExtensions
{
    private const double SideFaceNormalThreshold = 0.5;

    /// <summary>
    /// Возвращает боковые (вертикальные) грани элемента.
    /// Боковыми считаются грани, у которых Z-компонента нормали меньше порога.
    /// Рекурсивно обходит <see cref="GeometryInstance"/> для вложенных семейств.
    /// </summary>
    /// <param name="element">Элемент, геометрию которого анализируем.</param>
    /// <returns>Список боковых граней элемента.</returns>
    public static List<Face> GetSideFaces(this Element element)
    {
        static IEnumerable<Face> ExtractFaces(GeometryElement geo) =>
            geo.SelectMany(obj => obj switch
            {
                Solid solid => solid.Faces.Cast<Face>(),
                GeometryInstance instance => ExtractFaces(instance.GetSymbolGeometry()),
                _ => Enumerable.Empty<Face>()
            });

        return ExtractFaces(element.get_Geometry(new Options()))
            .Where(face => Math.Abs(face.ComputeNormal(new UV(0.5, 0.5)).Z) < SideFaceNormalThreshold)
            .ToList();
    }

    /// <summary>
    /// Извлекает основной солид элемента через его геометрию.
    /// Рекурсивно обходит <see cref="GeometryInstance"/> для вложенных семейств.
    /// Возвращает первый найденный солид с ненулевым объёмом.
    /// </summary>
    /// <param name="element">Элемент, из которого извлекаем солид.</param>
    /// <returns>Основной солид элемента или <c>null</c>, если не найден.</returns>
    public static Solid GetSolid(this Element element)
    {
        GeometryElement geo = element.get_Geometry(new Options());
        if (geo == null) return null;

        foreach (GeometryObject obj in geo)
        {
            if (obj is Solid solid && solid.Volume > 0) return solid;
            if (obj is GeometryInstance instance)
            {
                GeometryElement symbolGeo = instance.GetSymbolGeometry();
                foreach (GeometryObject symbolObj in symbolGeo)
                {
                    if (symbolObj is Solid symbolSolid && symbolSolid.Volume > 0)
                        return symbolSolid;
                }
            }
        }

        return null;
    }
}