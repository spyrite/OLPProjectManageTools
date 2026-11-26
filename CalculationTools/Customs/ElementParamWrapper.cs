using Autodesk.Revit.DB;
using System;

namespace CalculationTools.Customs;

public class ElementParamWrapper
{
    private readonly Element _element;

    public ElementParamWrapper(Element element)
    {
        _element = element;
        if (_element == null)
        {
            throw new ArgumentNullException(nameof(element));
        }
    }

    // Индексатор для Guid
    public Parameter this[Guid guid]
    {
        get { return _element.get_Parameter(guid); }
    }

    // Индексатор для BuiltInParameter (для полноты картины)
    public Parameter this[BuiltInParameter bip]
    {
        get { return _element.get_Parameter(bip); }
    }
}