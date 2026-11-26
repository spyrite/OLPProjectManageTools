using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Autodesk.Revit.UI.Selection;
using System.Collections.Generic;
using System.Linq;

namespace OLP.ExportTools.Revit.Commands
{
    [Transaction(TransactionMode.Manual)]
    public class ShowElementCreatorCommand : IExternalCommand
    {
        public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
        {
            UIDocument uidoc = commandData.Application.ActiveUIDocument;
            Document doc = uidoc.Document;

            if (!doc.IsWorkshared)
            {
                TaskDialog.Show("Ошибка", "Документ не использует Worksharing. Невозможно определить создателя.");
                return Result.Cancelled;
            }

            IList<Reference> selectedRefs = uidoc.Selection.PickObjects(ObjectType.Element, "Выберите элементы для проверки");
            if (selectedRefs == null || selectedRefs.Count == 0)
                return Result.Cancelled;

            // Получаем информацию о создателях с помощью LINQ
            IEnumerable<string> creatorDetails = selectedRefs.Select(reference =>
            {
                WorksharingTooltipInfo tooltipInfo = WorksharingUtils.GetWorksharingTooltipInfo(doc, reference.ElementId);
                string elementName = doc.GetElement(reference.ElementId).Name;
                return $"Элемент: {elementName}\nСоздатель: {tooltipInfo.Creator}";
            });

            string dialogMessage = string.Join("\n\n", creatorDetails);
            TaskDialog.Show("Создатель элемента", dialogMessage);

            return Result.Succeeded;
        }
    }
}
