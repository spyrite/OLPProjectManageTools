using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using CalculationTools.Customs;
using CalculationTools.Models;
using CalculationTools.Services;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Controls;

namespace CalculationTools.Revit.Commands;

[Transaction(TransactionMode.Manual)]
public class FormworkFoundation : IExternalCommand
{
    private static readonly Guid AreaParameterGuid = Guid.Parse("f3e15758-bc94-4ec3-8b4e-27349d0c9923");
    private const double JointZoneToleranceMm = 150.0;

    public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elementSet)
    {
        //Инициализация
        UIDocument uidoc = commandData.Application.ActiveUIDocument;
        Document doc = uidoc.Document;
        ICollection<ElementId> selectedIds = uidoc.Selection.GetElementIds();

        if (!selectedIds.Any()) return Result.Cancelled;

        List<Floor> selectedFounds = [.. new FilteredElementCollector(doc, selectedIds)
            .OfClass(typeof(Floor))
            .OfCategory(BuiltInCategory.OST_StructuralFoundation)
            .Cast<Floor>()];

        if (!selectedFounds.Any()) return Result.Cancelled;

        double toleranceFeet = UnitUtils.ConvertToInternalUnits(JointZoneToleranceMm, DisplayUnitType.DUT_MILLIMETERS);


        //Анализ деформационных швов (Settlement Joints)
        List<SettlementJointZone> jointZones = SettlementJointZoneFinder.FindZones(selectedFounds, toleranceFeet);
        List<FaceSegmentInJointZone> allSegments = [];

        foreach (Floor floor in selectedFounds)
        {
            foreach (Face face in floor.GetSideFaces())
            {
                foreach (SettlementJointZone zone in jointZones)
                {
                    double areaInZone = face.GetAreaInZone(zone.ZoneSolid);
                    if (areaInZone > 0)
                    {
                        allSegments.Add(new FaceSegmentInJointZone(floor, face, areaInZone));
                    }
                }
            }
        }

        List<FaceSegmentInJointZone> maxSegments = [.. allSegments
            .GroupBy(s => s.NormalDirection, new NormalDirectionComparer())
            .Select(g => g.OrderByDescending(s => s.AreaInZone).First())];

        Dictionary<Floor, double> areaByFloor = selectedFounds.ToDictionary(f => f, _ => 0.0);

        HashSet<Face> facesInZones = [with(new FaceGeometryComparer())];
        foreach (FaceSegmentInJointZone segment in allSegments)
        {
            facesInZones.Add(segment.OriginalFace);
        }

        //Посчет площадей граней за пределами зон деформационных швов
        foreach (Floor floor in selectedFounds)
        {
            foreach (Face face in floor.GetSideFaces())
            {
                if (!facesInZones.Contains(face))
                {
                    areaByFloor[floor] += face.Area;
                }
            }
        }

        //Корректировка результатов с учетом площадей внутри деформационных швов
        foreach (FaceSegmentInJointZone segment in maxSegments)
        {
            areaByFloor[segment.OwnerFloor] += segment.AreaInZone;
        }

        //Запись полученного результата в параметр
        using (Transaction tx = new(doc, "OLP: Определение площади опалубки ФП"))
        {
            tx.Start();

            foreach (Floor found in selectedFounds)
            {
                found.get_Parameter(AreaParameterGuid)?.Set(areaByFloor[found]);
            }

            tx.Commit();
        }

        return Result.Succeeded;
    }
}