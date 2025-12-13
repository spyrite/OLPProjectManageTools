using Autodesk.Revit.DB;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace OLP.ExportTools.Models
{
    public class ViewSheetModel
    {
        public string FileName { get; set; }
        public List<Line> CropShapeLines { get; set; }

        public ViewSheetModel() { }
    }
}
