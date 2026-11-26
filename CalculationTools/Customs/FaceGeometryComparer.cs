using Autodesk.Revit.DB;
using System;
using System.Collections.Generic;

namespace CalculationTools.Customs;

/// <summary>
/// Геометрический компаратор граней.
/// Считает две <see cref="Face"/> равными, если их нормали и центры
/// совпадают в пределах допуска. Нужен потому, что Revit API не переопределяет
/// <c>Equals</c> для граней — по умолчанию сравнение идёт по ссылке.
/// </summary>
public class FaceGeometryComparer : IEqualityComparer<Face>
{
    private const double Tolerance = 1e-6;

    /// <summary>
    /// Сравнивает две грани по нормали и центру.
    /// </summary>
    public bool Equals(Face x, Face y)
    {
        if (x == null && y == null) return true;
        if (x == null || y == null) return false;

        XYZ normalX = x.ComputeNormal(new UV(0.5, 0.5));
        XYZ normalY = y.ComputeNormal(new UV(0.5, 0.5));

        if (!normalX.IsAlmostEqualTo(normalY, Tolerance)) return false;

        XYZ centerX = GetFaceCenter(x);
        XYZ centerY = GetFaceCenter(y);

        return centerX.IsAlmostEqualTo(centerY, Tolerance);
    }

    /// <summary>
    /// Хэш на основе округлённых нормали и центра грани.
    /// </summary>
    public int GetHashCode(Face face)
    {
        if (face == null) return 0;

        XYZ normal = face.ComputeNormal(new UV(0.5, 0.5));
        XYZ center = GetFaceCenter(face);

        int normalHash = (int)(Math.Round(normal.X, 4) * 10000) ^
                        (int)(Math.Round(normal.Y, 4) * 10000) ^
                        (int)(Math.Round(normal.Z, 4) * 10000);

        int centerHash = (int)(Math.Round(center.X, 4) * 10000) ^
                        (int)(Math.Round(center.Y, 4) * 10000) ^
                        (int)(Math.Round(center.Z, 4) * 10000);

        return normalHash ^ centerHash;
    }

    /// <summary>
    /// Вычисляет геометрический центр грани: берёт середину UV-диапазона
    /// bounding box'а грани и проецирует её в 3D через <see cref="Face.Evaluate(UV)"/>.
    /// </summary>
    /// <param name="face">Грань, для которой ищем центр.</param>
    /// <returns>3D-координаты центра грани.</returns>
    private static XYZ GetFaceCenter(Face face)
    {
        BoundingBoxUV bbox = face.GetBoundingBox();
        UV center = new UV((bbox.Min.U + bbox.Max.U) / 2, (bbox.Min.V + bbox.Max.V) / 2);
        return face.Evaluate(center);
    }
}