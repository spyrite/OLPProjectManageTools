using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using OLP.ExportTools.Revit.Commands;
using Prism.Commands;
using Prism.Mvvm;
using Revit.Async;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;

namespace OLP.ExportTools.ViewModels
{
    public class ExtendedExportDWGVM : BindableBase
    {
        private Document _doc;
        private List<ViewSheet> _selectedViewSheets;

        private bool _topmost;
        public bool Topmost { get => _topmost; set => SetProperty(ref _topmost, value); }
            

        private bool _allowDrawCropShapes;
        public bool AllowDrawCropShapes
        { 
            get => _allowDrawCropShapes; 
            set
            {
                if(SetProperty(ref _allowDrawCropShapes, value))
                    Properties.ExtendedExportDWG.Default.DrawCropShapes = value;
            }
        }

        private List<string> _availableDWGSettings;
        public List<string> AvailableDWGSettings
        {
            get => _availableDWGSettings;
            set => SetProperty(ref _availableDWGSettings, value);
        }

        private string _selectedDWGSettingsName;
        public string SelectedDWGSettingsName
        {
            get => _selectedDWGSettingsName;
            set
            {
                if (SetProperty(ref _selectedDWGSettingsName, value))
                {
                    Properties.ExtendedExportDWG.Default.DWGSettings = value;
                }
            }  
        }

        private string _exportPath;
        public string ExportPath
        {
            get => _exportPath;
            set
            {
                if (!SetProperty(ref _exportPath, value))
                    Properties.ExtendedExportDWG.Default.ExportPath = value;
            }
        }

        private string _fileNameOrPrefix;
        public string FileNameOrPrefix
        {
            get => _fileNameOrPrefix;
            set => SetProperty(ref _fileNameOrPrefix, value);
        }

        public ExtendedExportDWGVM (List<ViewSheet> selectedViewSheets)
        {
            _topmost = false;
            _selectedViewSheets = selectedViewSheets;
            _doc = selectedViewSheets.First().Document;

            _availableDWGSettings = GetAvailableDWGSettings();
            _selectedDWGSettingsName = Properties.ExtendedExportDWG.Default.DWGSettings;
            _exportPath = Properties.ExtendedExportDWG.Default.ExportPath;
            _allowDrawCropShapes = Properties.ExtendedExportDWG.Default.DrawCropShapes;
        }

        private List<string> GetAvailableDWGSettings()
        {
            List<string> dwgSettings = ["<в сеансе>"];
            dwgSettings.AddRange([.. BaseExportOptions.GetPredefinedSetupNames(_doc)
                .Select(x => ExportDWGSettings.FindByName(_doc, x))
                .Where(x => x != null)
                .Select(x => x.Name)]);
            return dwgSettings;
        }

        private DelegateCommand editDWGSettings;
        public ICommand EditDWGSettings => editDWGSettings ??= new DelegateCommand(PerformEditDWGSettings);

        private async void PerformEditDWGSettings()
        {
            try
            {
                await RevitTask.RunAsync((uiapp) =>
                {
                    ExtendedExportDWG.CallExportSettingsDialog();
                    AvailableDWGSettings = GetAvailableDWGSettings();
                });
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message);
            }
        }

        private DelegateCommand browseExportPath;
        public ICommand BrowseExportPath => browseExportPath ??= new DelegateCommand(PerformBrowseExportPath);

        private void PerformBrowseExportPath()
        {
            Topmost = false;
            FileOpenDialog fileOpenDialog = new("Все файлы|*.*")
            {
                Title = "Задайте путь экспорта"
            };

            if (fileOpenDialog.Show() == ItemSelectionDialogResult.Confirmed)
            {
                ExportPath = Path.GetDirectoryName(ModelPathUtils.ConvertModelPathToUserVisiblePath(fileOpenDialog.GetSelectedModelPath()));
            }
            Topmost = true;
        }

        private DelegateCommand confirm;
        public ICommand Confirm => confirm ??= new DelegateCommand(PerformConfirm);

        private async void PerformConfirm()
        {
            try
            {
                await RevitTask.RunAsync((uiapp) =>
                {
                    ExtendedExportDWG.PerformExport();
                });
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message);
            }
        }
    }
}
