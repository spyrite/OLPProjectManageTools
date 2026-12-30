using Autodesk.Revit.DB;
using Prism.Commands;
using Prism.Mvvm;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;

namespace CalculationTools.ViewModels
{
    public class FormworkCalculationVM : BindableBase
    {
        public string TitleWithVersion { get => "Калькулятор опалубки v" + Assembly.GetExecutingAssembly().GetName().Version.ToString(); }

        //Сведения
        public string ProjectName { get => _doc.Title; }
        public string UserName { get => _doc.Application.Username; }

        private bool _showPreviewList;
        public bool ShowPreviewList
        {
            get => _showPreviewList;
            set
            {
                if (SetProperty(ref _showPreviewList, value))
                {
                    Properties.FormworkCalculation.Default.ShowPreviewList = _showPreviewList;
                    Properties.FormworkCalculation.Default.Save();
                }
            }
        }


        private readonly Document _doc;

        public FormworkCalculationVM(Document doc)
        {
            _doc = doc;
            _showPreviewList = Properties.FormworkCalculation.Default.ShowPreviewList;
        }


        #region Команды
        private DelegateCommand _helpOpenCommand;

        public ICommand HelpOpen => _helpOpenCommand ??= new DelegateCommand(PerformHelpOpen);

        private void PerformHelpOpen()
        {
            Process.Start(Properties.FormworkCalculation.Default.HelpURL);
        }

        private DelegateCommand calculateCommand;
        public ICommand CalculateCommand => calculateCommand ??= new DelegateCommand(Calculate);

        private void Calculate()
        {
        }
        #endregion
    }
}
