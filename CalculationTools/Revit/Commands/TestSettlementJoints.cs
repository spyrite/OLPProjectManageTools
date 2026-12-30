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

/// <summary>
/// Тестовая команда: визуализирует зоны деформационных швов через DirectShape.
/// Используется для отладки и проверки корректности построения солидов швов.
/// </summary>
[Transaction(TransactionMode.Manual)]
public class TestSettlementJoints : IExternalCommand
{
    private const double JointZoneToleranceMm = 150.0;
    private const string DirectShapeCategoryName = "Деформационные швы (тест)";

    public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elementSet)
    {
        UIDocument uidoc = commandData.Application.ActiveUIDocument;
        Document doc = uidoc.Document;
        ICollection<ElementId> selectedIds = uidoc.Selection.GetElementIds();

        if (!selectedIds.Any())
        {
            TaskDialog.Show("TestSettlementJoints", "Выберите хотя бы одну фундаментную плиту.");
            return Result.Cancelled;
        }

        List<Floor> selectedFounds = new FilteredElementCollector(doc, selectedIds)
            .OfClass(typeof(Floor))
            .OfCategory(BuiltInCategory.OST_StructuralFoundation)
            .Cast<Floor>()
            .ToList();

        if (!selectedFounds.Any())
        {
            TaskDialog.Show("TestSettlementJoints", "Среди выбранных элементов нет фундаментных плит.");
            return Result.Cancelled;
        }

        double toleranceFeet = UnitUtils.ConvertToInternalUnits(JointZoneToleranceMm, DisplayUnitType.DUT_MILLIMETERS);

        List<SettlementJointZoneModel> jointZones = SettlementJointZoneFinder.FindZones(selectedFounds, toleranceFeet);

        if (!jointZones.Any())
        {
            TaskDialog.Show("TestSettlementJoints", "Зоны деформационных швов не найдены.");
            return Result.Succeeded;
        }

        using (Transaction tx = new Transaction(doc, "Тест: Создание зон ДШ"))
        {
            tx.Start();

            foreach (SettlementJointZoneModel zone in jointZones)
            {
                DirectShape ds = DirectShape.CreateElement(doc, new ElementId(BuiltInCategory.OST_GenericModel));
                ds.SetShape(new List<GeometryObject> { zone.ZoneSolid });
                ds.Name = DirectShapeCategoryName;
            }

            tx.Commit();
        }

        TaskDialog.Show("TestSettlementJoints", $"Создано зон деформационных швов: {jointZones.Count}");
        return Result.Succeeded;
    }
}