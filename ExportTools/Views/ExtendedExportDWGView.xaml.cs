using MahApps.Metro.Controls;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

using OLP.ExportTools.Properties;
using OLP.ExportTools.ViewModels;

namespace OLP.ExportTools.Views
{
    /// <summary>
    /// Логика взаимодействия для ExtendedExportDWGView.xaml
    /// </summary>
    public partial class ExtendedExportDWGView : MetroWindow
    {
        public ExtendedExportDWGView(ExtendedExportDWGVM vm)
        {
            InitializeComponent();
            DataContext = vm; ;
        }

        private void OKButton_Click(object sender, System.Windows.RoutedEventArgs e)
        {
            DialogResult = true;
            ExtendedExportDWG.Default.Save();
            Close();
        }
    }
}
