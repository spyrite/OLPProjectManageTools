using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using CalculationTools.Customs;
using System.Collections.Generic;
using System.Linq;

namespace CalculationTools.Revit.Commands;

/// <summary>
/// Тестовая команда: визуализирует оболочки фундаментных плит через DirectShape.
/// Строит оболочки только вдоль швовых рёбер (компоненты), используя расширенный
/// солид соседней плиты для определения зоны шва.
/// Используется для отладки метода <see cref="FloorExtensions.CreateFloorShell"/>.
/// </summary>
[Transaction(TransactionMode.Manual)]
public class TestFloorShell : IExternalCommand
{
    private const double ShellToleranceMm = 150.0;

    public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elementSet)
    {
        UIDocument uidoc = commandData.Application.ActiveUIDocument;
        Document doc = uidoc.Document;
        ICollection<ElementId> selectedIds = uidoc.Selection.GetElementIds();

        if (!selectedIds.Any())
        {
            TaskDialog.Show("TestFloorShell", "Выберите хотя бы две фундаментные плиты.");
            return Result.Cancelled;
        }

        List<Floor> selectedFounds = new FilteredElementCollector(doc, selectedIds)
            .OfClass(typeof(Floor))
            .OfCategory(BuiltInCategory.OST_StructuralFoundation)
            .Cast<Floor>()
            .ToList();

        if (selectedFounds.Count < 2)
        {
            TaskDialog.Show("TestFloorShell", "Выберите хотя бы две фундаментные плиты для анализа швов.");
            return Result.Cancelled;
        }

        double toleranceFeet = UnitUtils.ConvertToInternalUnits(ShellToleranceMm, DisplayUnitType.DUT_MILLIMETERS);

        // Кэшируем расширенные солиды
        Dictionary<Floor, Solid> expandedSolids = new Dictionary<Floor, Solid>();
        foreach (Floor floor in selectedFounds)
        {
            Solid solid = floor.GetSolid();
            if (solid != null)
            {
                expandedSolids[floor] = solid.ExpandSolid(toleranceFeet);
            }
        }

        int createdCount = 0;
        int failedCount = 0;

        using (Transaction tx = new Transaction(doc, "Тест: Создание оболочек плит (швовые рёбра)"))
        {
            tx.Start();

            // Для каждой пары плит строим оболочки по компонентам швовых рёбер
            for (int i = 0; i < selectedFounds.Count; i++)
            {
                for (int j = i + 1; j < selectedFounds.Count; j++)
                {
                    Floor f1 = selectedFounds[i];
                    Floor f2 = selectedFounds[j];

                    if (!expandedSolids.TryGetValue(f1, out Solid exp1)) continue;
                    if (!expandedSolids.TryGetValue(f2, out Solid exp2)) continue;
                    if (exp1 == null || exp2 == null) continue;

                    List<List<Curve>> components1 = f1.GetJointPathComponents(exp2);
                    List<List<Curve>> components2 = f2.GetJointPathComponents(exp1);

                    // Строим оболочки для каждой компоненты
                    foreach (List<Curve> comp in components1)
                    {
                        Solid shell = f1.CreateFloorShell(toleranceFeet, comp);
                        if (shell == null)
                        {
                            failedCount++;
                            continue;
                        }

                        try
                        {
                            DirectShape ds = DirectShape.CreateElement(doc, new ElementId(BuiltInCategory.OST_GenericModel));
                            ds.SetShape(new List<GeometryObject> { shell });
                            ds.Name = $"Оболочка #{f1.Id.IntegerValue} (компонента)";
                            createdCount++;
                        }
                        catch
                        {
                            failedCount++;
                        }
                    }

                    foreach (List<Curve> comp in components2)
                    {
                        Solid shell = f2.CreateFloorShell(toleranceFeet, comp);
                        if (shell == null)
                        {
                            failedCount++;
                            continue;
                        }

                        try
                        {
                            DirectShape ds = DirectShape.CreateElement(doc, new ElementId(BuiltInCategory.OST_GenericModel));
                            ds.SetShape(new List<GeometryObject> { shell });
                            ds.Name = $"Оболочка #{f2.Id.IntegerValue} (компонента)";
                            createdCount++;
                        }
                        catch
                        {
                            failedCount++;
                        }
                    }
                }
            }

            tx.Commit();
        }

        TaskDialog.Show("TestFloorShell",
            $"Создано оболочек: {createdCount}\nНе удалось создать: {failedCount}");

        return Result.Succeeded;
    }
}