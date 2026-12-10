using System.Xml.Linq;
using GstFitGenerator.Core;

namespace GstFitGenerator.Tests;

// Listas de textos del HMI en XML (#71): las de las columnas AD-AK de la plantilla.
public class TextListTests
{
    private static Dictionary<string, List<(long Value, string Text)>> Lists(Project project) =>
        TextListWriter.Lists(project).ToDictionary(l => l.Name, l => l.Entries);

    [Fact]
    public void Lists_FakeProject_SameAsTemplateColumns()
    {
        var project = FakeProject.Create();
        project.FeatureIdDigits = 6;
        project.References[0].Features.Add(new Feature { ReserveTechnology = 2 });
        var lists = Lists(project);

        Assert.Equal(["CO_Traceability_Tech_Description", "CO_Traceability_Tech_ID", "CO_Traceability_Tech_Place", "CO_Traceability_Tech"], lists.Keys);
        // Offset sin ceros a la izquierda (referencia 01, tecnología 02, pointer 001 → 102001), ordenadas.
        var description = lists["CO_Traceability_Tech_Description"];
        Assert.Equal(description.OrderBy(e => e.Value).Select(e => e.Value), description.Select(e => e.Value));
        Assert.Contains((102001L, "W1"), description);
        Assert.Contains(description, e => e.Text == "Reserva");
        Assert.Contains((102001L, "010001"), lists["CO_Traceability_Tech_ID"]);
        Assert.Contains(lists["CO_Traceability_Tech_ID"], e => e.Text == "0");
        Assert.Contains((102001L, "1000R1"), lists["CO_Traceability_Tech_Place"]);
        Assert.Equal((0L, "No technology"), lists["CO_Traceability_Tech"][0]);
        Assert.Equal(11, lists["CO_Traceability_Tech"].Count);
        // Mismos offsets que la plantilla.
        Assert.Equal(Layout.Rows(project).Select(r => long.Parse(r.Offset)).Order(), description.Select(e => e.Value));
    }

    [Fact]
    public void Write_List_LikeTiaExport()
    {
        var xml = TextListWriter.Write("CO_Traceability_Tech", [(0, "No technology"), (1, ""), (2, "A & <B>")]);

        var doc = XDocument.Parse(xml);
        var list = doc.Root!.Element("Hmi.TextGraphicList.TextList")!;
        Assert.Equal(("Decimal", "CO_Traceability_Tech"), (list.Element("AttributeList")!.Element("ListRange")!.Value, list.Element("AttributeList")!.Element("Name")!.Value));
        var entries = list.Element("ObjectList")!.Elements("Hmi.TextGraphicList.TextListEntry").ToList();
        Assert.Equal(["0", "1", "2"], entries.Select(e => e.Element("AttributeList")!.Element("From")!.Value));
        Assert.All(entries, e => Assert.Equal(e.Element("AttributeList")!.Element("From")!.Value, e.Element("AttributeList")!.Element("To")!.Value));
        // El mismo texto en todos los idiomas.
        var items = entries[2].Descendants("MultilingualTextItem").ToList();
        Assert.Equal(TextListWriter.Cultures, items.Select(i => i.Element("AttributeList")!.Element("Culture")!.Value));
        Assert.All(items, i => Assert.Equal("A & <B>", i.Element("AttributeList")!.Element("Text")!.Element("body")!.Element("p")!.Value));
        // Sin espacios dentro de <Text>, como en la exportación de TIA.
        Assert.Contains("<Text><body><p>No technology</p></body></Text>", xml);
        Assert.Contains("<Text><body><p/></body></Text>", xml);
        // IDs únicos en hexadecimal.
        var ids = doc.Descendants().Select(e => e.Attribute("ID")?.Value).OfType<string>().ToList();
        Assert.Equal(ids.Count, ids.Distinct().Count());
        Assert.Contains("A", ids);
    }
}
