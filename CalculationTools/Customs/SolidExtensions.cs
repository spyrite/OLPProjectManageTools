using Autodesk.Revit.DB;
using System;
using System.Collections.Generic;
using System.Linq;

namespace CalculationTools.Customs;

/// <summary>
/// Расширения и утилиты для работы с <see cref="Solid"/>: расширение, проверка точек,
/// построение солидов зон деформационных швов.
/// </summary>
public static class SolidExtensions
{
    private const double ParallelNormalThreshold = 1e-4;
    private const double ShiftDistance = 10/304.8;
    private const int CheckPointsCount = 10;

    /// <summary>
    /// Возвращает суммарную площадь граней солида деформационного шва,
    /// прилегающих к данной плите. Для каждой грани зоны шва берём несколько точек,
    /// сдвигаем их внутрь плиты и проверяем через <see cref="IsPointInSolid"/>.
    /// Если все точки внутри солида плиты — грань прилегает, добавляем её площадь.
    /// </summary>
    /// <param name="zoneSolid">Солид зоны деформационного шва.</param>
    /// <param name="floor">Плита, для которой считаем площадь.</param>
    /// <returns>Площадь стен шва, прилегающих к плите.</returns>
    public static double GetAreaInZone(this Solid zoneSolid, Floor floor)
    {
        Solid floorSolid = floor.GetSolid();
        if (floorSolid == null) return 0.0;

        List<(Face Face, XYZ Normal)> sideFaces = zoneSolid.Faces
            .Cast<Face>()
            //Условие < 0.5 означает: «берём грани, у которых нормаль отклонена от вертикали больше чем на 60°»
            .Where(f => Math.Abs(f.ComputeNormal(new UV(0.5, 0.5)).Z) < 0.5)
            .Select(f => (f, f.ComputeNormal(new UV(0.5, 0.5))))
            .ToList();

        if (!sideFaces.Any()) return 0.0;

        double totalArea = 0.0;

        foreach ((Face sideFace, XYZ sideNormal) in sideFaces)
        {
            // Берём точки грани через UV-сетку
            List<XYZ> checkPoints = GetFaceCheckPoints(sideFace, CheckPointsCount);
            if (checkPoints.Count == 0) continue;

            totalArea += checkPoints.Any(p => floorSolid.IsPointInSolid(p + sideNormal * ShiftDistance)) ? sideFace.Area : 0;
        }

        return totalArea;
    }

    /// <summary>
    /// Возвращает точки грани через UV-сетку для проверки прилегания.
    /// </summary>
    private static List<XYZ> GetFaceCheckPoints(Face face, int count)
    {
        List<XYZ> points = new List<XYZ>();
        BoundingBoxUV bbox = face.GetBoundingBox();
        if (bbox == null) return points;

        double uRange = bbox.Max.U - bbox.Min.U;
        double vRange = bbox.Max.V - bbox.Min.V;

        if (uRange < 1e-9 || vRange < 1e-9) return points;

        int gridSize = (int)Math.Ceiling(Math.Sqrt(count));
        double uStep = uRange / (gridSize + 1);
        double vStep = vRange / (gridSize + 1);

        for (int i = 1; i <= gridSize && points.Count < count; i++)
        {
            for (int j = 1; j <= gridSize && points.Count < count; j++)
            {
                double u = bbox.Min.U + i * uStep;
                double v = bbox.Min.V + j * vStep;
                points.Add(face.Evaluate(new UV(u, v)));
            }
        }

        return points;
    }


    /// <summary>
    /// Возвращает площади стен шва по каждой плите из набора.
    /// </summary>
    public static Dictionary<Floor, double> GetAreasInZone(this Solid zoneSolid, List<Floor> floors) =>
        floors.ToDictionary(f => f, f => zoneSolid.GetAreaInZone(f));


    /// <summary>
    /// Расширяет солид на заданный offset.
    /// Основной путь — тесселяция граней со сдвигом вершин по нормалям и сборка через
    /// <see cref="TessellatedShapeBuilder"/>. При ошибке сборки (сложная геометрия,
    /// вогнутые углы) — fallback на bbox солида с расширением.
    /// </summary>
    /// <param name="solid">Исходный солид.</param>
    /// <param name="offset">Величина расширения в футах.</param>
    /// <returns>Расширенный солид или <c>null</c>, если не удалось построить.</returns>
    public static Solid ExpandSolid(this Solid solid, double offset)
    {
        // Основной путь: тесселяция со сдвигом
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
                        new List<XYZ> { p1, p2, p3 },
                        ElementId.InvalidElementId);
                    builder.AddFace(tessFace);
                }
            }

            builder.CloseConnectedFaceSet();
            builder.Build();

            TessellatedShapeBuilderResult result = builder.GetBuildResult();
            Solid expanded = result.GetGeometricalObjects()?.Cast<Solid>().FirstOrDefault();

            if (expanded != null) return expanded;
        }
        catch
        {
            // Тесселяция не справилась — переходим к fallback
        }

        // Fallback: расширяем через bbox солида (точнее, чем bbox элемента)
        return ExpandSolidByBBox(solid, offset);
    }

    /// <summary>
    /// Расширяет солид через его bbox: берёт bbox солида, расширяет на допуск
    /// по всем осям и строит новый солид. Точнее, чем bbox элемента, потому что
    /// bbox солида учитывает реальный поворот и форму плиты.
    /// </summary>
    /// <param name="solid">Исходный солид.</param>
    /// <param name="offset">Величина расширения в футах.</param>
    /// <returns>Расширенный солид или <c>null</c>, если bbox не удалось получить.</returns>
    private static Solid ExpandSolidByBBox(Solid solid, double offset)
    {
        try
        {
            BoundingBoxXYZ bbox = solid.GetBoundingBox();
            if (bbox == null) return null;

            XYZ min = bbox.Min - new XYZ(offset, offset, offset);
            XYZ max = bbox.Max + new XYZ(offset, offset, offset);

            CurveLoop bottomLoop = CurveLoop.Create(new List<Curve>
            {
                Line.CreateBound(min, new XYZ(max.X, min.Y, min.Z)),
                Line.CreateBound(new XYZ(max.X, min.Y, min.Z), new XYZ(max.X, max.Y, min.Z)),
                Line.CreateBound(new XYZ(max.X, max.Y, min.Z), new XYZ(min.X, max.Y, min.Z)),
                Line.CreateBound(new XYZ(min.X, max.Y, min.Z), min)
            });

            double height = max.Z - min.Z;
            return GeometryCreationUtilities.CreateExtrusionGeometry(
                new List<CurveLoop> { bottomLoop }, XYZ.BasisZ, height);
        }
        catch
        {
            return null;
        }
    }

    /// <summary>
    /// Проверяет принадлежность точки солиду: создаёт короткий отрезок из точки
    /// и проверяет его пересечение с солидом через <see cref="Solid.IntersectWithCurve"/>.
    /// Если есть пересечения — точка внутри солида (или на его границе).
    /// </summary>
    /// <param name="solid">Солид-контейнер.</param>
    /// <param name="point">Проверяемая точка.</param>
    /// <returns><c>true</c>, если точка лежит внутри солида.</returns>
    public static bool IsPointInSolid(this Solid solid, XYZ point)
    {
        try
        {
            // Короткий отрезок из точки (~3 мм)
            double length = 0.01;
            Curve curve = Line.CreateBound(point, point + new XYZ(length, length, 0));

            SolidCurveIntersection intersection = solid.IntersectWithCurve(curve, null);
            return intersection != null && intersection.SegmentCount > 0;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// Строит солид зоны шва как объём между двумя гранями.
    /// Берёт bounding box проекции меньшей грани на плоскость большей,
    /// выдавливает на расстояние между гранями.
    /// </summary>
    private static Solid BuildJointSolid(Face face1, Face face2, XYZ normal, double distance)
    {
        try
        {
            Face smallerFace = face1.Area < face2.Area ? face1 : face2;
            Face largerFace = face1.Area < face2.Area ? face2 : face1;

            Mesh mesh = smallerFace.Triangulate();
            if (mesh == null || mesh.NumTriangles == 0) return null;

            XYZ largerCenter = largerFace.GetFaceCenter();
            XYZ largerNormal = largerFace.ComputeNormal(new UV(0.5, 0.5));

            List<XYZ> projectedPoints = new List<XYZ>();
            for (int i = 0; i < mesh.NumTriangles; i++)
            {
                MeshTriangle tri = mesh.get_Triangle(i);
                for (int j = 0; j < 3; j++)
                {
                    XYZ vertex = tri.get_Vertex(j);
                    XYZ projected = ProjectPointOnPlane(vertex, largerCenter, largerNormal);
                    projectedPoints.Add(projected);
                }
            }

            XYZ projMin = new XYZ(
                projectedPoints.Min(p => p.X),
                projectedPoints.Min(p => p.Y),
                projectedPoints.Min(p => p.Z));
            XYZ projMax = new XYZ(
                projectedPoints.Max(p => p.X),
                projectedPoints.Max(p => p.Y),
                projectedPoints.Max(p => p.Z));

            XYZ extrusionDir = normal.Normalize();

            TessellatedShapeBuilder builder = new TessellatedShapeBuilder();
            builder.Target = TessellatedShapeBuilderTarget.Solid;
            builder.Fallback = TessellatedShapeBuilderFallback.Abort;
            builder.OpenConnectedFaceSet(false);

            AddBoxFaces(builder, projMin, projMax, extrusionDir, distance);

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

    /// <summary>
    /// Добавляет 6 граней параллелепипеда в <see cref="TessellatedShapeBuilder"/>.
    /// Каждая грань разбивается на два треугольника.
    /// </summary>
    private static void AddBoxFaces(TessellatedShapeBuilder builder, XYZ min, XYZ max, XYZ direction, double thickness)
    {
        XYZ[] corners = new XYZ[]
        {
            min,
            new XYZ(max.X, min.Y, min.Z),
            new XYZ(max.X, max.Y, min.Z),
            new XYZ(min.X, max.Y, min.Z),
            min + direction * thickness,
            new XYZ(max.X, min.Y, min.Z) + direction * thickness,
            new XYZ(max.X, max.Y, min.Z) + direction * thickness,
            new XYZ(min.X, max.Y, min.Z) + direction * thickness
        };

        int[][] faceIndices = new int[][]
        {
            new int[] { 0, 1, 2, 3 },
            new int[] { 4, 7, 6, 5 },
            new int[] { 0, 1, 5, 4 },
            new int[] { 2, 3, 7, 6 },
            new int[] { 1, 2, 6, 5 },
            new int[] { 0, 3, 7, 4 }
        };

        foreach (int[] faceIdx in faceIndices)
        {
            builder.AddFace(new TessellatedFace(
                new List<XYZ> { corners[faceIdx[0]], corners[faceIdx[1]], corners[faceIdx[2]] },
                ElementId.InvalidElementId));
            builder.AddFace(new TessellatedFace(
                new List<XYZ> { corners[faceIdx[0]], corners[faceIdx[2]], corners[faceIdx[3]] },
                ElementId.InvalidElementId));
        }
    }

    /// <summary>
    /// Проецирует точку на плоскость, заданную точкой и нормалью.
    /// </summary>
    private static XYZ ProjectPointOnPlane(XYZ point, XYZ planePoint, XYZ planeNormal)
    {
        XYZ vector = point - planePoint;
        double distance = vector.DotProduct(planeNormal);
        return point - planeNormal * distance;
    }



}