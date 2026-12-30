using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using CalculationTools.Customs;
using System.Collections.Generic;
using System.Linq;

namespace CalculationTools.Revit.Commands;

/// <summary>
/// Тестовая команда: визуализирует расширенные солиды фундаментных плит через DirectShape.
/// Используется для отладки метода <see cref="SolidExtensions.ExpandSolid"/>.
/// </summary>
[Transaction(TransactionMode.Manual)]
public class TestExpandSolid : IExternalCommand
{
    private const double ExpandToleranceMm = 150.0;

    public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elementSet)
    {
        UIDocument uidoc = commandData.Application.ActiveUIDocument;
        Document doc = uidoc.Document;
        ICollection<ElementId> selectedIds = uidoc.Selection.GetElementIds();

        if (!selectedIds.Any())
        {
            TaskDialog.Show("TestExpandSolid", "Выберите хотя бы одну фундаментную плиту.");
            return Result.Cancelled;
        }

        List<Floor> selectedFounds = new FilteredElementCollector(doc, selectedIds)
            .OfClass(typeof(Floor))
            .OfCategory(BuiltInCategory.OST_StructuralFoundation)
            .Cast<Floor>()
            .ToList();

        if (!selectedFounds.Any())
        {
            TaskDialog.Show("TestExpandSolid", "Среди выбранных элементов нет фундаментных плит.");
            return Result.Cancelled;
        }

        double toleranceFeet = UnitUtils.ConvertToInternalUnits(ExpandToleranceMm, DisplayUnitType.DUT_MILLIMETERS);

        int createdCount = 0;
        int failedCount = 0;

        using (Transaction tx = new Transaction(doc, "Тест: Создание расширенных солидов"))
        {
            tx.Start();

            foreach (Floor floor in selectedFounds)
            {
                Solid solid = floor.GetSolid();
                if (solid == null)
                {
                    failedCount++;
                    continue;
                }

                Solid expanded = floor.CreateExpandedSolid(toleranceFeet);
                if (expanded == null)
                {
                    failedCount++;
                    continue;
                }

                try
                {
                    DirectShape ds = DirectShape.CreateElement(doc, new ElementId(BuiltInCategory.OST_GenericModel));
                    ds.SetShape(new List<GeometryObject> { expanded });
                    ds.Name = $"Расширенный солид #{floor.Id.IntegerValue}";
                    createdCount++;
                }
                catch
                {
                    failedCount++;
                }
            }

            tx.Commit();
        }

        TaskDialog.Show("TestExpandSolid",
            $"Создано расширенных солидов: {createdCount}\nНе удалось создать: {failedCount}");

        return Result.Succeeded;
    }
}