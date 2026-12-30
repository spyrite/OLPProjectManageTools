using Autodesk.Revit.DB;
using CalculationTools.Customs;
using System.Collections.Generic;
using System.Linq;

namespace CalculationTools.Models;

/// <summary>
/// Зона деформационного шва между фундаментными плитами.
/// Содержит солид зоны и список плит, между которыми она расположена.
/// </summary>
public class SettlementJointZoneModel
{
    /// <summary>
    /// Солид зоны деформационного шва.
    /// </summary>
    public Solid ZoneSolid { get; }

    /// <summary>
    /// Плиты, между которыми расположена зона шва.
    /// </summary>
    public List<Floor> Floors { get; }

    public SettlementJointZoneModel(Solid zoneSolid, List<Floor> floors)
    {
        ZoneSolid = zoneSolid;
        Floors = floors;
    }

    /// <summary>
    /// Возвращает площади стен шва, прилегающих к каждой плите из <see cref="Floors"/>.
    /// </summary>
    public Dictionary<Floor, double> GetAreas() =>
        Floors.ToDictionary(f => f, f => ZoneSolid.GetAreaInZone(f));
}