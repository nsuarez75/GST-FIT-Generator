// XML de una pantalla de techs para importar en TIA (WinCC Comfort/Advanced). La parte fija (cabecera, botones,
// eventos, ScreenLocking, subtítulo) sale de TechScreen.template.xml; los recuadros, textos, faceplates y botones
// de pantalla anterior/siguiente se copian de las piezas de ejemplo de TechScreen.parts.xml y se rellenan.
using System.Globalization;
using System.Reflection;
using System.Xml.Linq;

namespace GstFitGenerator.Core;

public static class TechScreenWriter
{
    private static readonly Lazy<string> Template = new(() => Resource("TechScreen.template.xml"));
    // Con los espacios tal cual: dentro de <Text><body><p> un salto de línea de más se vería en el HMI.
    private static readonly Lazy<XElement> Parts = new(() => XElement.Parse(Resource("TechScreen.parts.xml"), LoadOptions.PreserveWhitespace));

    public static string FileName(Project project, TechScreenPage page) => Screen.Name(project.ScreenPrefix, page.Number) + ".xml";

    public static string Write(Project project, TechScreenPlan plan, TechScreenPage page)
    {
        var doc = XDocument.Parse(Template.Value, LoadOptions.PreserveWhitespace);
        var screen = doc.Root!.Element("Hmi.Screen.Screen")!;
        Set(screen, "Name", Screen.Name(project.ScreenPrefix, page.Number));
        Set(screen, "Number", Number(Screen.HmiNumber(project.ScreenPrefix, page.Number) ?? page.Number));
        Fit(screen, page.Style);

        // Subtítulo: el texto número N de la lista CO_Traceability_ID, que es la descripción de Screen Names.
        var subtitle = screen.Descendants("Hmi.Screen.Property").Single(p => p.Element("AttributeList")?.Element("Name")?.Value == "ProcessValue");
        subtitle.Descendants("Tag").Single().Element("Name")!.Value = IntValue(page.Number);

        var items = screen.Descendants("Hmi.Screen.ScreenLayer")
            .Single(l => l.Element("AttributeList")?.Element("Index")?.Value == "0")
            .Element("ObjectList")!;
        // Los botones de pantalla anterior/siguiente van a los lados del título, que está centrado.
        int center = Center(page.Style);
        if (plan.Neighbour(page, -1) is { } previous)
        {
            items.AddFirst(NavButton(project, previous, "btnPreviousScreen", 510 + center, "CC_ArrowLeftDoppel_24x24"));
        }
        if (plan.Neighbour(page, 1) is { } next)
        {
            items.AddFirst(NavButton(project, next, "btnNextScreen", 1342 + center, "CC_ArrowRightDoppel_24x24"));
        }

        int box = 0, row = 0, tab = 10;
        foreach (var b in page.Boxes)
        {
            // El estilo del recuadro: el de la pantalla, escalado si se le ha cambiado el tamaño.
            var s = b.Style;
            box++;
            items.Add(Rectangle(b, box, s));
            items.Add(Text($"txtBox_{box}", b.Title, b.Left, b.Top, b.Width, s.TitleHeight, s, title: true));
            foreach (var r in b.Rows)
            {
                row++;
                items.Add(Text($"txtTech_{row}", r.Text, r.Left, r.Top + (s.FaceplateHeight - s.LabelHeight) / 2, r.LabelWidth, s.LabelHeight, s, title: false));
                items.Add(Faceplate(r, row, tab++, s));
            }
        }

        // Los ID internos tienen que ser únicos en el documento; TIA los renumera al importar.
        var id = 0;
        foreach (var element in doc.Descendants().Where(e => e.Attribute("ID") is not null))
        {
            element.SetAttributeValue("ID", (id++).ToString("X", CultureInfo.InvariantCulture));
        }
        return "<?xml version=\"1.0\" encoding=\"utf-8\"?>\r\n" + doc.Root.ToString(SaveOptions.DisableFormatting).ReplaceLineEndings("\r\n") + "\r\n";
    }

    // La plantilla es de una pantalla de 1920x966. Con otro tamaño, la pantalla toma el del estilo (si no es el de las
    // pantallas del panel en TIA, TIA se cierra al importarla) y la parte fija se recoloca: el ScreenLocking y la línea de
    // la cabecera a todo lo ancho (y alto), los botones de la cabecera pegados a la derecha y el título y el subtítulo
    // centrados.
    private static void Fit(XElement screen, TechScreenStyle s)
    {
        Set(screen, "Width", Number(s.ScreenWidth));
        Set(screen, "Height", Number(s.ScreenHeight));
        int right = s.ScreenWidth - TechScreenStyle.DefaultScreenWidth;
        foreach (var item in screen.Descendants().Where(e => e.Element("AttributeList")?.Element("ObjectName") is not null))
        {
            switch (item.Element("AttributeList")!.Element("ObjectName")!.Value)
            {
                case "fpScreenLocking":
                    Set(item, "Width", Number(s.ScreenWidth));
                    // Como en la plantilla (964 en 966) y en las pantallas SICAR de 965 (964): sin llegar al borde de abajo.
                    Set(item, "Height", Number(Math.Min(s.ScreenHeight - 1, 964 + Math.Max(0, s.ScreenHeight - TechScreenStyle.DefaultScreenHeight))));
                    break;
                case "linLineHeader":
                    Set(item, "Width", Number(s.ScreenWidth));
                    break;
                case "btnLegend":
                case "btnInterlock":
                case "btnI4.0":
                    Shift(item, right);
                    break;
                case "txtTitleScreen":
                case "outSubtitleScreen":
                    Shift(item, Center(s));
                    break;
            }
        }
    }

    // Lo que se mueve lo centrado respecto a la plantilla de 1920 de ancho.
    private static int Center(TechScreenStyle s) => (s.ScreenWidth - TechScreenStyle.DefaultScreenWidth) / 2;

    private static void Shift(XElement item, int dx) =>
        Set(item, "Left", Number(int.Parse(item.Element("AttributeList")!.Element("Left")!.Value, CultureInfo.InvariantCulture) + dx));

    private static XElement NavButton(Project project, TechScreenPage target, string name, int left, string icon)
    {
        var button = Part("Hmi.Screen.Button");
        Set(button, "ObjectName", name);
        Set(button, "Left", Number(left));
        button.Element("LinkList")!.Element("PictureOff")!.Element("Name")!.Value = icon;
        var screenName = button.Descendants("Hmi.Event.FunctionListEntryParameter")
            .Single(p => p.Element("AttributeList")?.Element("Name")?.Value == "Screen name");
        screenName.Descendants("Value").Single().Element("Name")!.Value = Screen.Name(project.ScreenPrefix, target.Number);
        return button;
    }

    private static XElement Rectangle(TechScreenBox box, int number, TechScreenStyle s)
    {
        var rect = Part("Hmi.Screen.Rectangle");
        Set(rect, "ObjectName", $"rectBox_{number}");
        Set(rect, "BackColor", Rgb(s.BoxBack));
        Set(rect, "BorderColor", Rgb(s.BoxBorder));
        Set(rect, "BorderWidth", "1");
        Place(rect, box.Left, box.Top, box.Width, box.Height);
        return rect;
    }

    private static XElement Text(string name, string text, int left, int top, int width, int height, TechScreenStyle s, bool title)
    {
        var fontSize = title ? s.TitleFontSize : s.LabelFontSize;
        var field = Part("Hmi.Screen.TextField");
        Set(field, "ObjectName", name);
        Set(field, "FitToLargest", "false");
        Set(field, "BackFillStyle", title ? "Solid" : "Transparent");
        Set(field, "BackColor", title ? Rgb(s.TitleBack) : "255, 255, 255");
        Set(field, "ForeColor", Rgb(title ? s.TitleFore : s.LabelFore));
        Set(field, "HorizontalAlignment", title ? "Center" : "Left");
        Set(field, "VerticalAlignment", "Middle");
        Place(field, left, top, width, height);
        foreach (var font in field.Descendants("Hmi.Globalization.FontItem"))
        {
            Set(font, "FontFamily", "Tahoma");
            Set(font, "FontSize", Number(fontSize));
            Set(font, "FontStyle", "Bold");
        }
        foreach (var item in field.Descendants("MultilingualTextItem"))
        {
            item.Element("AttributeList")!.Element("Text")!.ReplaceWith(new XElement("Text", new XElement("body", new XElement("p", text))));
        }
        return field;
    }

    private static XElement Faceplate(TechScreenRow row, int number, int tabIndex, TechScreenStyle s)
    {
        var faceplate = Part("Hmi.Screen.FaceplateInstance");
        Set(faceplate, "ObjectName", $"fpTech_{number}");
        Set(faceplate, "TabIndex", Number(tabIndex));
        Place(faceplate, row.FaceplateLeft, row.Top, s.FaceplateWidth, s.FaceplateHeight);
        var tags = new Dictionary<string, string>
        {
            ["Status"] = $"Tech_Status_{row.MainPointer:000}",
            ["Reference_in"] = IntValue(row.Reference),
            ["Number_tech_in"] = IntValue(row.Technology),
            ["Position_tech_in"] = IntValue(row.Pointer),
        };
        foreach (var property in faceplate.Descendants("Hmi.Screen.InterfacePropertySimple"))
        {
            if (tags.TryGetValue(property.Element("AttributeList")!.Element("Name")!.Value, out var tag))
            {
                property.Descendants("Tag").Single().Element("Name")!.Value = tag;
            }
        }
        return faceplate;
    }

    // #RRGGBB -> "r, g, b", como escribe TIA los colores. Un color mal escrito sale negro.
    private static string Rgb(string hex)
    {
        var (r, g, b) = TechScreenColors.Parse(hex);
        return string.Create(CultureInfo.InvariantCulture, $"{r}, {g}, {b}");
    }

    // Variables internas del HMI con un valor fijo: Int_Value_022 vale 22.
    private static string IntValue(int value) => string.Create(CultureInfo.InvariantCulture, $"Int_Value_{value:000}");

    private static void Place(XElement item, int left, int top, int width, int height)
    {
        Set(item, "Left", Number(left));
        Set(item, "Top", Number(top));
        Set(item, "Width", Number(width));
        Set(item, "Height", Number(height));
    }

    // Ancho y alto de una pantalla o de la plantilla de pantallas exportadas de TIA (#74): el tamaño que hay que
    // poner para ese panel. Error si el XML no es una pantalla o no trae un tamaño válido.
    public static (int Width, int Height) ReadScreenSize(string xml)
    {
        XDocument doc;
        try
        {
            doc = XDocument.Parse(xml);
        }
        catch (System.Xml.XmlException e)
        {
            throw new InvalidDataException(L.T("No es un XML válido: {0}", e.Message));
        }
        var attributes = doc.Root?.Elements()
            .FirstOrDefault(e => e.Name.LocalName is "Hmi.Screen.Screen" or "Hmi.Screen.ScreenTemplate")
            ?.Element("AttributeList")
            ?? throw new InvalidDataException(L.T("No es una pantalla ni una plantilla de pantallas exportada de TIA."));
        int Size(string name) =>
            int.TryParse(attributes.Element(name)?.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var v)
            && v is >= TechScreenStyle.MinScreenSize and <= TechScreenStyle.MaxScreenSize
                ? v
                : throw new InvalidDataException(L.T("La pantalla no trae un {0} válido.", name));
        return (Size("Width"), Size("Height"));
    }

    private static XElement Part(string tag) => new(Parts.Value.Element(tag) ?? throw new InvalidOperationException($"Falta la pieza {tag}."));

    private static void Set(XElement item, string attribute, string value) =>
        (item.Element("AttributeList")?.Element(attribute) ?? throw new InvalidOperationException($"{item.Name} no tiene {attribute}.")).Value = value;

    private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);

    private static string Resource(string name)
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(name)
            ?? throw new InvalidOperationException($"Falta el recurso {name}.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
