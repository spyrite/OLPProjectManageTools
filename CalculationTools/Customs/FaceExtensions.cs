using Autodesk.Revit.DB;
using System.Collections.Generic;
using System.Linq;

namespace CalculationTools.Customs;

/// <summary>
/// Расширения для <see cref="Face"/>: площадь, поиск соседних фундаментов,
/// извлечение части грани внутри зоны деформационного шва.
/// </summary>
public static class FaceExtensions
{
    private const double ProximityToleranceMm = 150.0;
    private const double DegenerateAreaThreshold = 1e-9;
    private const double FaceExtrusionThickness = 0.001;

    /// <summary>
    /// Возвращает площадь грани через встроенное свойство Revit API.
    /// Работает для любых типов граней (планарные, цилиндрические и т.д.).
    /// </summary>
    public static double GetArea(this Face face) => face.Area;

    /// <summary>
    /// Проверяет, есть ли рядом фундаментная плита.
    /// Строит призму из тесселяции грани (выдавленную на допуск) и проверяет
    /// пересечение с элементами категории <see cref="BuiltInCategory.OST_StructuralFoundation"/>.
    /// Сначала быстрый отсев по bounding box, затем точная проверка по солиду.
    /// </summary>
    /// <param name="face">Проверяемая грань.</param>
    /// <param name="doc">Документ Revit.</param>
    /// <returns><c>true</c>, если рядом найдена фундаментная плита.</returns>
    public static bool HasNearbyFoundationSlabs(this Face face, Document doc)
    {
        double toleranceFeet = UnitUtils.ConvertToInternalUnits(ProximityToleranceMm, DisplayUnitType.DUT_MILLIMETERS);

        Mesh mesh = face.Triangulate();
        if (mesh == null || mesh.NumTriangles == 0) return false;

        List<XYZ> points = [];
        for (int i = 0; i < mesh.NumTriangles; i++)
        {
            MeshTriangle t = mesh.get_Triangle(i);
            points.Add(t.get_Vertex(0));
            points.Add(t.get_Vertex(1));
            points.Add(t.get_Vertex(2));
        }

        XYZ min = new(points.Min(p => p.X), points.Min(p => p.Y), points.Min(p => p.Z));
        XYZ max = new(points.Max(p => p.X), points.Max(p => p.Y), points.Max(p => p.Z));
        XYZ tol = new(toleranceFeet, toleranceFeet, toleranceFeet);
        Outline outline = new(min - tol, max + tol);

        FilteredElementCollector candidates = new FilteredElementCollector(doc)
            .OfCategory(BuiltInCategory.OST_StructuralFoundation)
            .WherePasses(new BoundingBoxIntersectsFilter(outline));

        if (!candidates.Any()) return false;

        for (int i = 0; i < mesh.NumTriangles; i++)
        {
            MeshTriangle t = mesh.get_Triangle(i);
            XYZ p1 = t.get_Vertex(0);
            XYZ p2 = t.get_Vertex(1);
            XYZ p3 = t.get_Vertex(2);

            XYZ normal = (p2 - p1).CrossProduct(p3 - p1);
            if (normal.GetLength() < DegenerateAreaThreshold) continue;
            normal = normal.Normalize();

            CurveLoop profile = CurveLoop.Create([
                Line.CreateBound(p1, p2),
                Line.CreateBound(p2, p3),
                Line.CreateBound(p3, p1)
            ]);

            Solid prism = GeometryCreationUtilities.CreateExtrusionGeometry([profile], normal, toleranceFeet);
            if (prism == null) continue;

            if (candidates.WherePasses(new ElementIntersectsSolidFilter(prism)).Any())
                return true;
        }

        return false;
    }

    /// <summary>
    /// Возвращает площадь части грани, попадающей внутрь солида зоны деформационного шва.
    /// Основной путь — boolean intersection тонкого солида грани с зоной.
    /// При падении boolean-операции — fallback на тесселяцию с проверкой каждого треугольника.
    /// </summary>
    /// <param name="face">Исходная грань.</param>
    /// <param name="zoneSolid">Солид зоны деформационного шва.</param>
    /// <returns>Площадь части грани внутри зоны (0, если пересечения нет).</returns>
    public static double GetAreaInZone(this Face face, Solid zoneSolid)
    {
        try
        {
            Solid faceSolid = CreateFaceSolid(face, FaceExtrusionThickness);
            if (faceSolid == null) return 0;

            Solid intersection = BooleanOperationsUtils.ExecuteBooleanOperation(
                faceSolid, zoneSolid, BooleanOperationsType.Intersect);

            if (intersection == null) return 0;

            XYZ originalNormal = face.ComputeNormal(new UV(0.5, 0.5));

            foreach (Face interFace in intersection.Faces)
            {
                XYZ interNormal = interFace.ComputeNormal(new UV(0.5, 0.5));

                if (originalNormal.IsAlmostEqualTo(interNormal, 1e-4) ||
                    originalNormal.IsAlmostEqualTo(interNormal.Negate(), 1e-4))
                {
                    return interFace.Area;
                }
            }

            return 0;
        }
        catch
        {
            return GetAreaInZoneByTessellation(face, zoneSolid);
        }
    }

    /// <summary>
    /// Строит тонкий солид из тесселяции грани: каждый треугольник выдавливается
    /// по своей нормали на заданную толщину, все призмы объединяются через boolean union.
    /// Используется как основа для точного intersection с зоной шва.
    /// </summary>
    /// <param name="face">Грань, из которой строим солид.</param>
    /// <param name="thickness">Толщина выдавливания в футах.</param>
    /// <returns>Объединённый солид грани или <c>null</c>, если тесселяция пуста.</returns>
    private static Solid CreateFaceSolid(Face face, double thickness)
    {
        Mesh mesh = face.Triangulate();
        if (mesh == null || mesh.NumTriangles == 0) return null;

        Solid result = null;

        for (int i = 0; i < mesh.NumTriangles; i++)
        {
            MeshTriangle triangle = mesh.get_Triangle(i);
            XYZ p1 = triangle.get_Vertex(0);
            XYZ p2 = triangle.get_Vertex(1);
            XYZ p3 = triangle.get_Vertex(2);

            XYZ normal = (p2 - p1).CrossProduct(p3 - p1);
            if (normal.GetLength() < 1e-9) continue;
            normal = normal.Normalize();

            CurveLoop profile = CurveLoop.Create([
                Line.CreateBound(p1, p2),
                Line.CreateBound(p2, p3),
                Line.CreateBound(p3, p1)
            ]);

            Solid prism = GeometryCreationUtilities.CreateExtrusionGeometry([profile], normal, thickness);
            if (prism == null) continue;

            result = result == null ? prism
                : BooleanOperationsUtils.ExecuteBooleanOperation(result, prism, BooleanOperationsType.Union);
        }

        return result;
    }

    /// <summary>
    /// Fallback-расчёт площади части грани внутри зоны без boolean-операций:
    /// суммирует площади треугольников тесселяции, чьи центры лежат внутри солида зоны.
    /// Точность зависит от плотности тесселяции.
    /// </summary>
    /// <param name="face">Исходная грань.</param>
    /// <param name="zoneSolid">Солид зоны деформационного шва.</param>
    /// <returns>Приблизительная площадь части грани внутри зоны.</returns>
    private static double GetAreaInZoneByTessellation(Face face, Solid zoneSolid)
    {
        Mesh mesh = face.Triangulate();
        if (mesh == null) return 0;

        double areaInZone = 0;

        for (int i = 0; i < mesh.NumTriangles; i++)
        {
            MeshTriangle triangle = mesh.get_Triangle(i);
            XYZ center = (triangle.get_Vertex(0) + triangle.get_Vertex(1) + triangle.get_Vertex(2)) / 3;

            if (IsPointInSolid(center, zoneSolid))
            {
                XYZ p1 = triangle.get_Vertex(0);
                XYZ p2 = triangle.get_Vertex(1);
                XYZ p3 = triangle.get_Vertex(2);
                areaInZone += (p2 - p1).CrossProduct(p3 - p1).GetLength() / 2.0;
            }
        }

        return areaInZone;
    }

    /// <summary>
    /// Проверяет принадлежность точки солиду: строит крошечный кубик вокруг точки
    /// и делает boolean intersection с целевым солидом. Если объём пересечения
    /// больше нуля — точка внутри.
    /// </summary>
    /// <param name="point">Проверяемая точка.</param>
    /// <param name="solid">Солид-контейнер.</param>
    /// <returns><c>true</c>, если точка лежит внутри солида.</returns>
    private static bool IsPointInSolid(XYZ point, Solid solid)
    {
        double epsilon = 0.001;
        XYZ min = point - new XYZ(epsilon, epsilon, epsilon);
        XYZ max = point + new XYZ(epsilon, epsilon, epsilon);

        CurveLoop bottomLoop = CurveLoop.Create([
            Line.CreateBound(min, new XYZ(max.X, min.Y, min.Z)),
            Line.CreateBound(new XYZ(max.X, min.Y, min.Z), new XYZ(max.X, max.Y, min.Z)),
            Line.CreateBound(new XYZ(max.X, max.Y, min.Z), new XYZ(min.X, max.Y, min.Z)),
            Line.CreateBound(new XYZ(min.X, max.Y, min.Z), min)
        ]);

        double height = max.Z - min.Z;
        Solid pointSolid = GeometryCreationUtilities.CreateExtrusionGeometry([bottomLoop], XYZ.BasisZ, height);

        if (pointSolid == null) return false;

        try
        {
            Solid intersection = BooleanOperationsUtils.ExecuteBooleanOperation(
                pointSolid, solid, BooleanOperationsType.Intersect);
            return intersection != null && intersection.Volume > 0;
        }
        catch
        {
            return false;
        }
    }
}