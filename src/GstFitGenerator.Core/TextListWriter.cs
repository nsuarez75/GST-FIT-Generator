// Listas de textos del HMI (WinCC Comfort/Advanced) en XML para importar en TIA: las mismas que salen en las
// columnas AD-AK de la plantilla Excel y que antes se copiaban a mano. El texto es igual en todos los idiomas.
using System.Globalization;
using System.Security;
using System.Text;

namespace GstFitGenerator.Core;

public static class TextListWriter
{
    // Idiomas del proyecto de TIA de referencia.
    public static readonly string[] Cultures = ["es-ES", "en-US", "de-DE"];

    public const string Description = "CO_Traceability_Tech_Description";
    public const string FeatureId = "CO_Traceability_Tech_ID";
    public const string Place = "CO_Traceability_Tech_Place";
    public const string Technologies = "CO_Traceability_Tech";

    public static string FileName(string list) => list + ".xml";

    // Las cuatro listas: nombre y entradas (valor → texto), ordenadas por valor.
    public static List<(string Name, List<(long Value, string Text)> Entries)> Lists(Project project)
    {
        var rows = Layout.Rows(project);
        List<(long, string)> Of(Func<LayoutRow, string> text) => rows
            .Select(r => (long.Parse(r.Offset, CultureInfo.InvariantCulture), text(r)))
            .OrderBy(e => e.Item1)
            .ToList();

        return
        [
            (Description, Of(r => r.Feature.IsReserve ? ExcelWriters.ReserveText : r.Feature.ClientReference)),
            (FeatureId, Of(r => r.Feature.IsReserve ? "0" : project.FeatureIdText(r.Feature.FeatureId))),
            (Place, Of(r => r.Feature.IsReserve || r.Feature.Fixtures.Count == 0 ? "" : r.Feature.Fixtures[0].LayoutName)),
            (Technologies, project.Technologies.OrderBy(t => t.Number).Select(t => ((long)t.Number, t.Name)).ToList()),
        ];
    }

    public static string Write(string name, IEnumerable<(long Value, string Text)> entries)
    {
        var sb = new StringBuilder();
        var id = 0;
        string Next() => (id++).ToString("X", CultureInfo.InvariantCulture);
        void Texts(string composition, string? text, string indent)
        {
            sb.Append(indent).Append("<MultilingualText ID=\"").Append(Next()).Append("\" CompositionName=\"").Append(composition).Append("\">\n");
            sb.Append(indent).Append("  <ObjectList>\n");
            foreach (var culture in Cultures)
            {
                sb.Append(indent).Append("    <MultilingualTextItem ID=\"").Append(Next()).Append("\" CompositionName=\"Items\">\n");
                sb.Append(indent).Append("      <AttributeList>\n");
                sb.Append(indent).Append("        <Culture>").Append(culture).Append("</Culture>\n");
                // Sin espacios ni saltos dentro de <Text>: se verían en el HMI.
                sb.Append(indent).Append("        ").Append(text is null ? "<Text />"
                    : text.Length == 0 ? "<Text><body><p/></body></Text>"
                    : $"<Text><body><p>{SecurityElement.Escape(text)}</p></body></Text>").Append('\n');
                sb.Append(indent).Append("      </AttributeList>\n");
                sb.Append(indent).Append("    </MultilingualTextItem>\n");
            }
            sb.Append(indent).Append("  </ObjectList>\n");
            sb.Append(indent).Append("</MultilingualText>\n");
        }

        sb.Append("<?xml version=\"1.0\" encoding=\"utf-8\"?>\n<Document>\n  <Engineering version=\"V19\" />\n");
        sb.Append("  <DocumentInfo>\n    <ExportSetting>WithDefaults</ExportSetting>\n  </DocumentInfo>\n");
        sb.Append("  <Hmi.TextGraphicList.TextList ID=\"").Append(Next()).Append("\">\n");
        sb.Append("    <AttributeList>\n      <ListRange>Decimal</ListRange>\n      <Name>").Append(SecurityElement.Escape(name)).Append("</Name>\n    </AttributeList>\n");
        sb.Append("    <ObjectList>\n");
        Texts("Comment", null, "      ");
        foreach (var (value, text) in entries)
        {
            var v = value.ToString(CultureInfo.InvariantCulture);
            sb.Append("      <Hmi.TextGraphicList.TextListEntry ID=\"").Append(Next()).Append("\" CompositionName=\"Entries\">\n");
            sb.Append("        <AttributeList>\n          <DefaultEntry>false</DefaultEntry>\n          <EntryType>SingleValue</EntryType>\n");
            sb.Append("          <From>").Append(v).Append("</From>\n          <To>").Append(v).Append("</To>\n        </AttributeList>\n");
            sb.Append("        <ObjectList>\n");
            Texts("Text", text ?? "", "          ");
            sb.Append("        </ObjectList>\n");
            sb.Append("      </Hmi.TextGraphicList.TextListEntry>\n");
        }
        sb.Append("    </ObjectList>\n  </Hmi.TextGraphicList.TextList>\n</Document>\n");
        return sb.ToString();
    }
}
