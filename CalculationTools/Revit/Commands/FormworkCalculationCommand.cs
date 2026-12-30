using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using CalculationTools.Views;
using Revit.Async;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Controls;

namespace CalculationTools.Revit.Commands
{
    internal class FormworkCalculationCommand : IExternalCommand
    {
        public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
        {
            UIApplication uiApp = commandData.Application;
            Document doc = commandData.Application.ActiveUIDocument.Document;
            RevitTask.Initialize(uiApp);
            try
            {
                new FormworkCalculationView(new ViewModels.FormworkCalculationVM(doc)).Show();
                return Result.Succeeded;
            }
            catch (Exception ex)
            {
                TaskDialog.Show("Ошибка запуска", ex.StackTrace);
                return Result.Failed;
            }
        }
    }
}
