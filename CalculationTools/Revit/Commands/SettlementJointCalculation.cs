using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using CalculationTools.Customs;
using CalculationTools.Models;
using CalculationTools.Services;
using System;
using System.Collections.Generic;
using System.Linq;

namespace CalculationTools.Revit.Commands;

[Transaction(TransactionMode.Manual)]
public class SettlementJointCalculation : IExternalCommand
{
    private const double JointZoneToleranceMm = 150.0;
    private static readonly Guid AreaParameterGuid = Guid.Parse("f3e15758-bc94-4ec3-8b4e-27349d0c9923");

    public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elementSet)
    {
        UIDocument uidoc = commandData.Application.ActiveUIDocument;
        Document doc = uidoc.Document;
        ICollection<ElementId> selectedIds = uidoc.Selection.GetElementIds();

        if (!selectedIds.Any())
        {
            TaskDialog.Show("FormworkFoundation", "Выберите хотя бы одну фундаментную плиту.");
            return Result.Cancelled;
        }

        List<Floor> selectedFounds = new FilteredElementCollector(doc, selectedIds)
            .OfClass(typeof(Floor))
            .OfCategory(BuiltInCategory.OST_StructuralFoundation)
            .Cast<Floor>()
            .ToList();

        if (!selectedFounds.Any())
        {
            TaskDialog.Show("FormworkFoundation", "Среди выбранных элементов нет фундаментных плит.");
            return Result.Cancelled;
        }

        double toleranceFeet = UnitUtils.ConvertToInternalUnits(
            JointZoneToleranceMm, DisplayUnitType.DUT_MILLIMETERS);

        List<SettlementJointZoneModel> jointZones = SettlementJointZoneFinder
            .FindZones(selectedFounds, toleranceFeet);

        Dictionary<Floor, double> areaByFloor = selectedFounds
            .ToDictionary(f => f, _ => 0.0);

        foreach (SettlementJointZoneModel zone in jointZones)
        {
            foreach (KeyValuePair<Floor, double> kv in zone.GetAreas())
                areaByFloor[kv.Key] += kv.Value;
        }

        using (Transaction tx = new Transaction(doc, "Запись площадей деформационных швов"))
        {
            tx.Start();

            foreach (KeyValuePair<Floor, double> kv in areaByFloor)
            {
                Parameter param = kv.Key.get_Parameter(AreaParameterGuid);
                if (param != null && !param.IsReadOnly)
                {
                    param.Set(kv.Value);
                }
            }

            tx.Commit();
        }

        return Result.Succeeded;
    }
}