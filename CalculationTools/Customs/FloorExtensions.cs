using Autodesk.Revit.DB;
using System.Collections.Generic;
using System.Linq;

namespace CalculationTools.Customs;

/// <summary>
/// Расширения для <see cref="Floor"/>: построение оболочки вокруг плиты.
/// </summary>
public static class FloorExtensions
{
    /// <summary>
    /// Возвращает связные компоненты швовых рёбер контура нижней грани плиты.
    /// Ребро считается швовым, если хотя бы одна из 10 проверочных точек
    /// (равномерно распределённых вдоль ребра на середине толщины плиты)
    /// попадает внутрь расширенного солида <paramref name="otherExpandedSolid"/>.
    /// Компоненты — это последовательные швовые рёбра в порядке обхода контура;
    /// разрыв в последовательности начинает новую компоненту.
    /// </summary>
    /// <param name="floor">Плита, у которой ищем швовые рёбра.</param>
    /// <param name="otherExpandedSolid">Солид соседней плиты, расширенный на допуск.</param>
    /// <returns>Список компонент, каждая — список последовательных швовых рёбер.</returns>
    public static List<List<Curve>> GetJointPathComponents(this Floor floor, Solid otherExpandedSolid)
    {
        List<List<Curve>> components = new List<List<Curve>>();
        if (otherExpandedSolid == null) return components;

        Solid solid = floor.GetSolid();
        if (solid == null) return components;

        Face bottomFace = solid.Faces.Cast<Face>()
            .FirstOrDefault(f => f.ComputeNormal(new UV(0.5, 0.5)).Z < -0.9);
        if (bottomFace == null) return components;

        IList<CurveLoop> loops = bottomFace.GetEdgesAsCurveLoops();
        if (loops == null || loops.Count == 0) return components;

        // Получаем толщину плиты и уровень середины толщины
        Parameter thicknessParam = floor.get_Parameter(BuiltInParameter.FLOOR_ATTR_THICKNESS_PARAM);
        if (thicknessParam == null) return components;

        double thickness = thicknessParam.AsDouble();
        if (thickness <= 0) return components;

        BoundingBoxXYZ bbox = solid.GetBoundingBox();
        if (bbox == null) return components;

        double midZ = bbox.Min.Z + thickness / 2.0;

        const int checkPointsCount = 10;

        List<Curve> currentComponent = null;
        foreach (Curve curve in loops[0])
        {
            bool isJoint = false;

            // Проверяем 10 точек вдоль ребра
            for (int i = 1; i <= checkPointsCount; i++)
            {
                double param = (double)i / (checkPointsCount + 1);
                XYZ pointOnCurve = curve.Evaluate(param, true);
                XYZ checkPoint = new XYZ(pointOnCurve.X, pointOnCurve.Y, midZ);

                if (otherExpandedSolid.IsPointInSolid(checkPoint))
                {
                    isJoint = true;
                    break;
                }
            }

            if (isJoint)
            {
                if (currentComponent == null)
                {
                    currentComponent = new List<Curve>();
                    components.Add(currentComponent);
                }
                currentComponent.Add(curve);
            }
            else
            {
                currentComponent = null;
            }
        }

        return components;
    }

    /// <summary>
    /// Строит расширенный солид плиты: берёт контур нижней грани, расширяет его
    /// на заданный допуск через <see cref="CurveLoop.CreateViaOffset"/> и выдавливает
    /// на толщину плиты. Работает для плит любой формы.
    /// </summary>
    /// <param name="floor">Фундаментная плита.</param>
    /// <param name="toleranceFeet">Величина расширения контура в футах.</param>
    /// <returns>Расширенный солид плиты или <c>null</c>, если не удалось построить.</returns>
    public static Solid CreateExpandedSolid(this Floor floor, double toleranceFeet)
    {
        try
        {
            Solid solid = floor.GetSolid();
            if (solid == null) return null;

            Parameter thicknessParam = floor.get_Parameter(BuiltInParameter.FLOOR_ATTR_THICKNESS_PARAM);
            if (thicknessParam == null) return null;

            double thickness = thicknessParam.AsDouble();
            if (thickness <= 0) return null;

            Face bottomFace = solid.Faces.Cast<Face>()
                .FirstOrDefault(f => f.ComputeNormal(new UV(0.5, 0.5)).Z < -0.9);

            if (bottomFace == null) return null;

            IList<CurveLoop> loops = bottomFace.GetEdgesAsCurveLoops();
            if (loops == null || loops.Count == 0) return null;

            CurveLoop originalLoop = loops[0];

            XYZ faceNormal = bottomFace.ComputeNormal(new UV(0.5, 0.5));
            CurveLoop expandedLoop = CurveLoop.CreateViaOffset(originalLoop, toleranceFeet, faceNormal);

            if (expandedLoop == null) return null;

            return GeometryCreationUtilities.CreateExtrusionGeometry(
                new List<CurveLoop> { expandedLoop }, faceNormal.Negate(), thickness);
        }
        catch
        {
            return null;
        }
    }

    /// <summary>
    /// Строит оболочку вокруг плиты методом swept geometry **только вдоль заданных рёбер**
    /// <paramref name="pathCurves"/>. Открытый path не создаёт артефактов на углах, потому что
    /// профиль не проходит через вогнутые повороты периметра.
    /// </summary>
    /// <param name="floor">Плита.</param>
    /// <param name="toleranceFeet">Ширина оболочки (допуск) в футах.</param>
    /// <param name="pathCurves">Цепочка швовых рёбер как путь.</param>
    /// <returns>Солид частичной оболочки или <c>null</c>.</returns>
    public static Solid CreateFloorShell(this Floor floor, double toleranceFeet, List<Curve> pathCurves)
    {
        try
        {
            if (pathCurves == null || pathCurves.Count == 0) return null;

            Solid solid = floor.GetSolid();
            if (solid == null) return null;

            Parameter thicknessParam = floor.get_Parameter(BuiltInParameter.FLOOR_ATTR_THICKNESS_PARAM);
            if (thicknessParam == null) return null;

            double thickness = thicknessParam.AsDouble();
            if (thickness <= 0) return null;

            Face bottomFace = solid.Faces.Cast<Face>()
                .FirstOrDefault(f => f.ComputeNormal(new UV(0.5, 0.5)).Z < -0.9);
            if (bottomFace == null) return null;

            CurveLoop path = CurveLoop.Create(pathCurves);

            Curve firstCurve = pathCurves[0];
            XYZ attachmentPoint = firstCurve.GetEndPoint(0);
            Transform derivs = firstCurve.ComputeDerivatives(0, true);
            XYZ tangent = derivs.BasisX.Normalize();

            BoundingBoxUV bboxUV = bottomFace.GetBoundingBox();
            UV centerUV = new UV(
                (bboxUV.Min.U + bboxUV.Max.U) / 2,
                (bboxUV.Min.V + bboxUV.Max.V) / 2);
            XYZ centerPoint = bottomFace.Evaluate(centerUV);

            XYZ vertical = XYZ.BasisZ;

            XYZ toEdge = attachmentPoint - centerPoint;
            XYZ outward = (toEdge - tangent * toEdge.DotProduct(tangent)).Normalize();
            if (outward.DotProduct(toEdge) < 0)
                outward = outward.Negate();

            XYZ p1 = attachmentPoint;
            XYZ p2 = attachmentPoint + outward * toleranceFeet;
            XYZ p3 = p2 + vertical * thickness;
            XYZ p4 = attachmentPoint + vertical * thickness;

            CurveLoop profile = CurveLoop.Create(new List<Curve>
            {
                Line.CreateBound(p1, p2),
                Line.CreateBound(p2, p3),
                Line.CreateBound(p3, p4),
                Line.CreateBound(p4, p1)
            });

            return GeometryCreationUtilities.CreateSweptGeometry(
                path, 0, 0, new List<CurveLoop> { profile });
        }
        catch
        {
            return null;
        }
    }
}