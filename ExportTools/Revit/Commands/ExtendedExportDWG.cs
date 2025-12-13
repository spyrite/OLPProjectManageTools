using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using OLP.ExportTools.ViewModels;
using OLP.ExportTools.Views;

namespace OLP.ExportTools.Revit.Commands
{
    [Transaction(TransactionMode.Manual)]
    public class ExtendedExportDWG : IExternalCommand
    {
        private static UIApplication _uiapp;
        private static UIDocument _uidoc;
        private static Document _doc;

        private List<ViewSheet> _selectedViewSheets;
        private ExtendedExportDWGVM _viewModel;

        public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elementSet)
        {
            _uiapp = commandData.Application;
            _uidoc = _uiapp.ActiveUIDocument;
            _doc = _uidoc.Document;

            _selectedViewSheets = _uidoc.Selection.GetElementIds()
                .Select(id => _doc.GetElement(id))
                .Where(elem => elem is ViewSheet)
                .Cast<ViewSheet>().ToList();

            if (!_selectedViewSheets.Any()) 
            { 
                new MessageView("Расширенный экспорт DWG", "Не выбрано ни одного листа.\nКоманда отменена.", 150, 300, ButtonsVisibility.Ok).ShowDialog();
                return Result.Cancelled;
            }

            try
            {
                _viewModel = new(_selectedViewSheets);
                new ExtendedExportDWGView(_viewModel).Show();
                return Result.Succeeded;
            }
            catch (Exception ex)
            {
                TaskDialog.Show("Ошибка запуска", $"{ex.Message}\n\n{ex.StackTrace}");
                return Result.Failed;
            }
        }

        public static Result CallExportSettingsDialog()
        {
            RevitCommandId commandId = RevitCommandId.LookupPostableCommandId(PostableCommand.ExportOptionsExportSetupsDWGOrDXF);
            _uiapp.PostCommand(commandId);
            return Result.Succeeded; 
        }

        public static Result PerformExport()
        {
            

            return Result.Succeeded;
        }
    }
}
