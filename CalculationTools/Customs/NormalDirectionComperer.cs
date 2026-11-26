using Autodesk.Revit.DB;
using System;
using System.Collections.Generic;

namespace CalculationTools.Customs;

/// <summary>
/// Компаратор направлений нормалей без учёта знака.
/// Противоположные нормали (например, две соприкасающиеся грани) считаются равными.
/// Используется для группировки параллельных частей граней в зоне деформационного шва.
/// </summary>
public class NormalDirectionComparer : IEqualityComparer<XYZ>
{
    private const double Tolerance = 1e-4;

    /// <summary>
    /// Сравнивает два вектора как направления: совпадение или противоположность считаются равенством.
    /// </summary>
    public bool Equals(XYZ x, XYZ y)
    {
        if (x == null && y == null) return true;
        if (x == null || y == null) return false;

        return x.IsAlmostEqualTo(y, Tolerance) ||
               x.IsAlmostEqualTo(y.Negate(), Tolerance);
    }

    /// <summary>
    /// Хэш на основе абсолютных значений компонент, чтобы противоположные векторы давали одинаковый хэш.
    /// </summary>
    public int GetHashCode(XYZ obj)
    {
        if (obj == null) return 0;

        return (int)(Math.Round(Math.Abs(obj.X), 4) * 10000) ^
               (int)(Math.Round(Math.Abs(obj.Y), 4) * 10000) ^
               (int)(Math.Round(Math.Abs(obj.Z), 4) * 10000);
    }
}