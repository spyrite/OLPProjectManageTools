using Autodesk.Revit.DB;
using System.Collections.Generic;

namespace CalculationTools.Models;

/// <summary>
/// Зона деформационного шва: солид области между двумя соприкасающимися
/// фундаментными плитами и список этих плит.
/// </summary>
public class SettlementJointZone
{
    /// <summary>Солид зоны шва, построенный как пересечение расширенных bounding box'ов плит.</summary>
    public Solid ZoneSolid { get; }

    /// <summary>Плиты, образующие эту зону шва.</summary>
    public IReadOnlyList<Floor> ParticipatingFloors { get; }

    public SettlementJointZone(Solid solid, List<Floor> floors)
    {
        ZoneSolid = solid;
        ParticipatingFloors = floors;
    }
}

/// <summary>
/// Часть боковой грани фундаментной плиты, попадающая в зону деформационного шва.
/// Хранит владельца (плиту), исходную грань и вычисленную площадь внутри зоны.
/// </summary>
public class FaceSegmentInJointZone
{
    /// <summary>Плита, которой принадлежит исходная грань.</summary>
    public Floor OwnerFloor { get; }

    /// <summary>Исходная грань целиком (часть, попавшая в зону шва).</summary>
    public Face OriginalFace { get; }

    /// <summary>Площадь части грани внутри зоны деформационного шва.</summary>
    public double AreaInZone { get; }

    public FaceSegmentInJointZone(Floor ownerFloor, Face originalFace, double areaInZone)
    {
        OwnerFloor = ownerFloor;
        OriginalFace = originalFace;
        AreaInZone = areaInZone;
    }

    /// <summary>Нормаль исходной грани в её центре — используется как ключ группировки параллельных частей.</summary>
    public XYZ NormalDirection => OriginalFace.ComputeNormal(new UV(0.5, 0.5));
}