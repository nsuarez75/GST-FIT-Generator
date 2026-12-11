using System.Xml.Linq;
using GstFitGenerator.Core;

namespace GstFitGenerator.Tests;

public class TechScreenTests
{
    private static Project WithStart(int reference = 1, int start = 7)
    {
        var project = FakeProject.Create();
        project.ScreenPrefix = "CO_0000_100";
        FakeProject.Screen(project, reference, start);
        return project;
    }

    private static string Summary(TechScreenPage page) =>
        string.Join(" | ", page.Boxes.Select(b => b.Title + ": " + string.Join(", ", b.Rows.Select(r => r.Text))));

    [Fact]
    public void Plan_Fixtures_OneBoxEach()
    {
        var plan = TechScreens.Plan(WithStart());

        var page = Assert.Single(plan.Pages);
        Assert.Equal(7, page.Number);
        // W1 se hace en dos fixtures pero sale una vez, en el primero.
        Assert.Equal("1000FIX01: 1000R1 - W1, 1000R1 - W2_01, 1000R1 - W3 | 3000FIX01: 3000M1 - MARCA | 4000FIX01: 4000V1 - CAM", Summary(page));
        Assert.Empty(plan.Warnings);
        Assert.Empty(plan.Errors);
    }

    [Fact]
    public void Plan_Assets_ColumnsInNaturalOrder()
    {
        var project = WithStart();
        var features = project.References[0].Features;
        features.Insert(0, FakeProject.Make("W9", 1, 10009, FakeProject.Fx("1000FIX01", "1000R10")));
        features.Add(FakeProject.Make("W8", 1, 10008, FakeProject.Fx("1000FIX01", "1000R2")));

        var box = TechScreens.Plan(project).Pages[0].Boxes[0];

        Assert.Equal(["1000R1 - W1", "1000R1 - W2_01", "1000R1 - W3", "1000R2 - W8", "1000R10 - W9"], box.Rows.Select(r => r.Text));
        Assert.Equal(3, box.Rows.Select(r => r.Left).Distinct().Count());
    }

    [Fact]
    public void Plan_ShortNames_ChangesTitlesAndTexts()
    {
        var project = WithStart();
        project.TechScreens.ShortNames["1000FIX01"] = "OP10";
        project.TechScreens.ShortNames["1000R1"] = "R10.1";

        var box = TechScreens.Plan(project).Pages[0].Boxes[0];

        Assert.Equal("OP10", box.Title);
        Assert.Equal("R10.1 - W1", box.Rows[0].Text);
    }

    [Fact]
    public void Plan_MissingTechnologyOrFixture_SkipsOrWarns()
    {
        var project = WithStart();
        var features = project.References[0].Features;
        features.Add(FakeProject.Make("SIN_FX", 1, 10010));
        features.Add(new Feature { ClientReference = "SIN_TECH", Type = 999 });
        FakeProject.Screen(project, 1, 7);

        var plan = TechScreens.Plan(project);

        Assert.DoesNotContain("SIN_TECH", Summary(plan.Pages[0]));
        Assert.Contains($"{TechScreens.NoFixture}: SIN_FX", Summary(plan.Pages[0]));
        Assert.Single(plan.Warnings);
    }

    [Fact]
    public void Plan_Faceplate_TakesVariablesFromLayout()
    {
        var plan = TechScreens.Plan(WithStart());

        var marca = plan.Pages[0].Boxes.SelectMany(b => b.Rows).Single(r => r.Text.EndsWith("MARCA"));

        Assert.Equal((1, 3, 1, 4), (marca.Reference, marca.Technology, marca.Pointer, marca.MainPointer));
    }

    [Fact]
    public void Plan_LongColumn_ContinuesBeside()
    {
        var project = WithStart();
        for (var i = 0; i < TechScreens.RowsPerColumn(new TechScreenStyle()) + 5; i++)
        {
            project.References[0].Features.Add(FakeProject.Make($"X{i}", 1, 20000 + i, FakeProject.Fx("5000FIX01", "5000R1")));
        }
        FakeProject.Screen(project, 1, 7);

        var box = TechScreens.Plan(project).Pages[0].Boxes.Single(b => b.Title == "5000FIX01");

        Assert.Equal(2, box.Rows.Select(r => r.Left).Distinct().Count());
        Assert.True(box.Rows.Max(r => r.Top) + new TechScreenStyle().FaceplateHeight <= new TechScreenStyle().AreaBottom);
    }

    private static void ManyFixtures(Project project, int count = 60)
    {
        // Muchos fixtures de un Asset cada uno, que no caben en una pantalla.
        for (var f = 0; f < count; f++)
        {
            for (var i = 0; i < 10; i++)
            {
                project.References[0].Features.Add(FakeProject.Make($"F{f}_{i}", 1, 30000 + f * 10 + i, FakeProject.Fx($"{6000 + f}FIX01", $"{6000 + f}R1")));
            }
        }
    }

    [Fact]
    public void Plan_BoxesDoNotFit_ErrorAndNoNextScreen()
    {
        var project = WithStart();
        ManyFixtures(project);
        FakeProject.Screen(project, 1, 7);

        var plan = TechScreens.Plan(project);

        // Todos siguen en la 7, aunque no quepan: no pasan solos a la siguiente.
        Assert.Equal([7], plan.Pages.Select(p => p.Number));
        Assert.Contains(plan.Errors, e => e.StartsWith("Pantalla 7") && e.Contains("no cabe"));
    }

    [Fact]
    public void Plan_TwoReferencesInOneScreen_Error()
    {
        var project = WithStart(1, 7);
        var second = Storage.Clone(project.References[0]);
        second.Number = 2;
        project.References.Add(second);
        FakeProject.Screen(project, 2, 7);

        Assert.Contains(TechScreens.Plan(project).Errors, e => e.StartsWith("Pantalla 7") && e.Contains("Ref1") && e.Contains("Ref2"));

        var slot = TechScreens.Plan(project).Slots.First(s => s.Reference == 2);
        project.TechScreens.BoxEdits.RemoveAll(e => e.Reference == 2);
        FakeProject.Screen(project, 2, 9);
        var plan = TechScreens.Plan(project);
        Assert.Empty(plan.Errors);
        Assert.Equal([(7, 1), (9, 2)], plan.Pages.Select(p => (p.Number, p.Reference)));
    }

    [Fact]
    public void Plan_UnassignedOrOutOfRange_WarnsOrErrors()
    {
        var project = FakeProject.Create();
        var plan = TechScreens.Plan(project);
        Assert.Empty(plan.Pages);
        Assert.Contains(plan.Warnings, w => w.StartsWith("Ref1") && w.Contains("sin pantalla") && w.Contains("1000FIX01"));

        TechScreenEdits.Assign(project, plan.Slots.First(), 25);
        Assert.Contains(TechScreens.Plan(project).Errors, e => e.Contains("25"));
    }

    [Fact]
    public void Plan_SameFeatureCount_SameSize()
    {
        var project = FakeProject.Create();
        // 3000FIX01 y 4000FIX01 tienen una feature cada uno, con textos de largo distinto.
        project.TechScreens.ShortNames["3000M1"] = "UN NOMBRE CORTO MUY LARGO";
        FakeProject.Screen(project, 1, 7);

        var boxes = TechScreens.Plan(project).Pages[0].Boxes;
        var a = boxes.Single(b => b.Title == "3000FIX01");
        var b = boxes.Single(b => b.Title == "4000FIX01");
        Assert.Equal((a.Width, a.Height), (b.Width, b.Height));
        Assert.NotEqual(a.Width, boxes.Single(x => x.Title == "1000FIX01").Width);
    }

    [Fact]
    public void Plan_Reserves_OnlyWithScreen()
    {
        var project = WithStart();
        project.References[0].Features.Add(new Feature { ReserveTechnology = 2 });
        project.Technologies[2].Name = "Arco";

        var plan = TechScreens.Plan(project);
        Assert.DoesNotContain(plan.Pages, p => p.IsReserves);
        Assert.Contains(plan.Warnings, w => w.StartsWith("Reservas"));

        FakeProject.Screen(project, 0, 20);
        var reserves = Assert.Single(TechScreens.Plan(project).Pages, p => p.IsReserves);

        Assert.Equal(20, reserves.Number);
        Assert.Equal("Ref1 · Arco: Arco - 4", Summary(reserves));
    }

    [Fact]
    public void FillDescriptions_EmptyOnes_FillsOnlyThose()
    {
        var project = WithStart();
        project.References[0].Features.Add(new Feature { ReserveTechnology = 2 });
        FakeProject.Screen(project, 0, 9);
        project.Screens[8].Description = "Mía";

        Assert.True(TechScreens.FillDescriptions(project, TechScreens.Plan(project)));

        Assert.Equal("Ref1 Techs", project.Screens[6].Description);
        Assert.Equal("Mía", project.Screens[8].Description);
        Assert.False(TechScreens.FillDescriptions(project, TechScreens.Plan(project)));
    }

    [Fact]
    public void Xml_Page_HasNameNumberSubtitleAndFaceplates()
    {
        var project = WithStart();
        var plan = TechScreens.Plan(project);
        var page = plan.Pages[0];

        var xml = TechScreenWriter.Write(project, plan, page);
        var doc = XDocument.Parse(xml);
        var screen = doc.Root!.Element("Hmi.Screen.Screen")!;

        Assert.Equal("CO_0000_106_Traceability_07.xml", TechScreenWriter.FileName(project, page));
        Assert.Equal("CO_0000_106_Traceability_07", screen.Element("AttributeList")!.Element("Name")!.Value);
        Assert.Equal("106", screen.Element("AttributeList")!.Element("Number")!.Value);
        Assert.Contains(screen.Descendants("Tag"), t => t.Element("Name")!.Value == "Int_Value_007");
        var faceplates = screen.Descendants("Hmi.Screen.FaceplateInstance")
            .Where(f => f.Element("AttributeList")!.Element("FaceplateTypeName")!.Value.Contains("TechLayout"))
            .ToList();
        Assert.Equal(5, faceplates.Count);
        var marca = faceplates.Single(f => Tags(f)["Status"] == "Tech_Status_004");
        Assert.Equal(("Int_Value_001", "Int_Value_003", "Int_Value_001"), (Tags(marca)["Reference_in"], Tags(marca)["Number_tech_in"], Tags(marca)["Position_tech_in"]));
        Assert.Equal("Form_TECH", Tags(marca)["Number_Tech_out"]);
        // Sin espacios ni saltos de línea dentro de los textos.
        Assert.Contains(doc.Descendants("p"), p => p.Value == "1000R1 - W1");
        Assert.All(doc.Descendants("p"), p => Assert.Equal(p.Value.Trim(), p.Value));
        var ids = doc.Descendants().Select(e => e.Attribute("ID")?.Value).OfType<string>().ToList();
        Assert.Equal(ids.Count, ids.Distinct().Count());
        // Solo hay una pantalla de la Ref1: sin botones de pantalla anterior ni siguiente.
        Assert.DoesNotContain(doc.Descendants("ObjectName"), n => n.Value is "btnNextScreen" or "btnPreviousScreen");
    }

    [Fact]
    public void Xml_SeveralPages_ButtonsLinkSameReference()
    {
        var project = FakeProject.Create();
        project.ScreenPrefix = "CO_0000_100";
        ManyFixtures(project);
        FakeProject.Spread(project, 1, 7);
        var plan = TechScreens.Plan(project);
        Assert.Empty(plan.Errors);

        var first = XDocument.Parse(TechScreenWriter.Write(project, plan, plan.Pages[0]));
        var second = XDocument.Parse(TechScreenWriter.Write(project, plan, plan.Pages[1]));

        Assert.Equal("CO_0000_107_Traceability_08", Target(first, "btnNextScreen"));
        Assert.Null(Target(first, "btnPreviousScreen"));
        Assert.Equal("CO_0000_106_Traceability_07", Target(second, "btnPreviousScreen"));
    }

    [Fact]
    public void Xml_ScreensWithGap_ButtonsLinkNextOfSameReference()
    {
        var project = WithStart();
        var plan = TechScreens.Plan(project);
        TechScreenEdits.Assign(project, plan.Slots.Single(s => s.Key == "4000FIX01"), 12);
        plan = TechScreens.Plan(project);

        Assert.Equal([7, 12], plan.Pages.Select(p => p.Number));
        Assert.Equal("CO_0000_111_Traceability_12", Target(XDocument.Parse(TechScreenWriter.Write(project, plan, plan.Pages[0])), "btnNextScreen"));
        Assert.Equal("CO_0000_106_Traceability_07", Target(XDocument.Parse(TechScreenWriter.Write(project, plan, plan.Pages[1])), "btnPreviousScreen"));
    }

    [Fact]
    public void Run_TechScreens_WritesInSubfolder()
    {
        var project = WithStart();
        var folder = Path.Combine(Path.GetTempPath(), "gstfit-test-" + Guid.NewGuid().ToString("N"));
        try
        {
            var options = new GenerationOptions { Template = false, FitExcel = false, TableInfoDb = false, ConfigReferenceFb = false, CheckTechDb = false, TextLists = false };

            var written = Generation.Run(project, FakeProject.Catalog(), options, folder, new DateOnly(2026, 10, 28));

            Assert.Equal([Path.Combine(folder, "Pantallas", "CO_0000_106_Traceability_07.xml")], written);
            Assert.Equal("Ref1 Techs", project.Screens[6].Description);
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    [Fact]
    public void NaturalComparer_NumberedNames_SortsNaturally()
    {
        Assert.Equal(["5000R1", "5000R2", "5000R10"], new[] { "5000R10", "5000R2", "5000R1" }.Order(NaturalComparer.Instance));
    }

    private static Dictionary<string, string> Tags(XElement faceplate) =>
        faceplate.Descendants("Hmi.Screen.InterfacePropertySimple")
            .ToDictionary(p => p.Element("AttributeList")!.Element("Name")!.Value, p => p.Descendants("Tag").Single().Element("Name")!.Value);

    private static string? Target(XDocument doc, string button) =>
        doc.Descendants("Hmi.Screen.Button")
            .SingleOrDefault(b => b.Element("AttributeList")!.Element("ObjectName")!.Value == button)?
            .Descendants("Hmi.Event.FunctionListEntryParameter")
            .Single(p => p.Element("AttributeList")!.Element("Name")!.Value == "Screen name")
            .Descendants("Value").Single().Element("Name")!.Value;

    [Fact]
    public void Xml_CustomStyle_UsesColorsFontsAndSpacing()
    {
        var project = WithStart();
        var style = project.TechScreens.Style;
        style.BoxBack = "#102030";
        style.TitleFore = "#FF0000";
        style.LabelFontSize = 20;
        style.RowHeight = 50;
        var plan = TechScreens.Plan(project);
        var page = plan.Pages[0];

        var rows = page.Boxes[0].Rows;
        Assert.Equal(50, rows[1].Top - rows[0].Top);
        var doc = XDocument.Parse(TechScreenWriter.Write(project, plan, page));
        var rect = doc.Descendants("Hmi.Screen.Rectangle").First();
        Assert.Equal("16, 32, 48", rect.Element("AttributeList")!.Element("BackColor")!.Value);
        var title = doc.Descendants("Hmi.Screen.TextField").First(t => t.Element("AttributeList")!.Element("ObjectName")!.Value == "txtBox_1");
        Assert.Equal("255, 0, 0", title.Element("AttributeList")!.Element("ForeColor")!.Value);
        var label = doc.Descendants("Hmi.Screen.TextField").First(t => t.Element("AttributeList")!.Element("ObjectName")!.Value == "txtTech_1");
        Assert.All(label.Descendants("FontSize"), f => Assert.Equal("20", f.Value));
    }

    private static Dictionary<string, (int Left, int Top, int Width, int Height)> Placed(XDocument doc) =>
        doc.Descendants().Where(e => e.Element("AttributeList")?.Element("ObjectName") is not null && e.Element("AttributeList")!.Element("Left") is not null)
            .ToDictionary(e => e.Element("AttributeList")!.Element("ObjectName")!.Value, e =>
            {
                int Get(string a) => int.Parse(e.Element("AttributeList")!.Element(a)!.Value);
                return (Get("Left"), Get("Top"), Get("Width"), Get("Height"));
            });

    private static (int Width, int Height) ScreenSize(XDocument doc)
    {
        var a = doc.Root!.Element("Hmi.Screen.Screen")!.Element("AttributeList")!;
        return (int.Parse(a.Element("Width")!.Value), int.Parse(a.Element("Height")!.Value));
    }

    [Fact]
    public void Xml_DefaultResolution_IsTheTemplate()
    {
        var project = WithStart();
        var plan = TechScreens.Plan(project);
        var doc = XDocument.Parse(TechScreenWriter.Write(project, plan, plan.Pages[0]));

        Assert.Equal((1920, 966), ScreenSize(doc));
        var placed = Placed(doc);
        Assert.Equal((0, 0, 1920, 964), placed["fpScreenLocking"]);
        Assert.Equal(1784, placed["btnLegend"].Left);
        Assert.Equal(585, placed["txtTitleScreen"].Left);
        Assert.Equal(686, placed["outSubtitleScreen"].Left);
        Assert.Equal(1920, placed["linLineHeader"].Width);
    }

    [Fact]
    public void Xml_Resolution_SizesScreenAndMovesFixedParts()
    {
        var project = WithStart();
        for (var f = 0; f < 60; f++)
        {
            for (var i = 0; i < 10; i++)
            {
                project.References[0].Features.Add(FakeProject.Make($"F{f}_{i}", 1, 30000 + f * 10 + i, FakeProject.Fx($"{6000 + f}FIX01", $"{6000 + f}R1")));
            }
        }
        project.TechScreens.Style.ScreenWidth = 1280;
        project.TechScreens.Style.ScreenHeight = 1024;
        project.TechScreens.BoxEdits.Clear();
        FakeProject.Spread(project, 1, 7);
        var plan = TechScreens.Plan(project);
        Assert.Empty(plan.Errors);
        var doc = XDocument.Parse(TechScreenWriter.Write(project, plan, plan.Pages[0]));

        Assert.Equal((1280, 1024), ScreenSize(doc));
        var placed = Placed(doc);
        Assert.Equal((0, 0, 1280, 1022), placed["fpScreenLocking"]);
        Assert.Equal(1280, placed["linLineHeader"].Width);
        // Botones de la cabecera pegados a la derecha; título, subtítulo y flechas, centrados.
        Assert.Equal(1144, placed["btnLegend"].Left);
        Assert.Equal(1007, placed["btnInterlock"].Left);
        Assert.Equal(870, placed["btnI4.0"].Left);
        Assert.Equal(265, placed["txtTitleScreen"].Left);
        Assert.Equal(366, placed["outSubtitleScreen"].Left);
        Assert.Equal(1022, placed["btnNextScreen"].Left);
        // Los recuadros caben en el lienzo de esa pantalla.
        Assert.All(plan.Pages.SelectMany(p => p.Boxes), b => Assert.True(b.Right <= 1280 - 16 && b.Bottom <= 1024 - 126));
    }

    // Panel de 1920x1080 en TIA V19: su plantilla CC_0000_ScreenTemplate y sus pantallas de trazabilidad miden 1920x965,
    // con el ScreenLocking de 964 y el resto de la parte fija como en la plantilla de la app.
    [Fact]
    public void Xml_1920x965_LikeTheSicarScreensOfThePanel()
    {
        var project = WithStart();
        project.TechScreens.Style.ScreenHeight = 965;
        var plan = TechScreens.Plan(project);
        var doc = XDocument.Parse(TechScreenWriter.Write(project, plan, plan.Pages[0]));

        Assert.Equal((1920, 965), ScreenSize(doc));
        var placed = Placed(doc);
        Assert.Equal((0, 0, 1920, 964), placed["fpScreenLocking"]);
        Assert.Equal(1784, placed["btnLegend"].Left);
        Assert.Equal(585, placed["txtTitleScreen"].Left);
        Assert.Equal(965 - 126, plan.Pages[0].Style.AreaBottom);
    }

    [Fact]
    public void Xml_TallerScreen_ScreenLockingGrows()
    {
        var project = WithStart();
        project.TechScreens.Style.ScreenHeight = 1080;
        var plan = TechScreens.Plan(project);
        var doc = XDocument.Parse(TechScreenWriter.Write(project, plan, plan.Pages[0]));

        Assert.Equal((1920, 1080), ScreenSize(doc));
        Assert.Equal((0, 0, 1920, 1078), Placed(doc)["fpScreenLocking"]);
    }

    [Theory]
    [InlineData("Hmi.Screen.ScreenTemplate", "1920", "965", 1920, 965)]
    [InlineData("Hmi.Screen.Screen", "1920", "966", 1920, 966)]
    public void ReadScreenSize_ExportedFromTia_TakesWidthAndHeight(string tag, string width, string height, int w, int h)
    {
        var xml = $"""
            <?xml version="1.0" encoding="utf-8"?>
            <Document>
              <Engineering version="V19" />
              <{tag} ID="0">
                <AttributeList>
                  <Height>{height}</Height>
                  <Name>CC_0000_ScreenTemplate</Name>
                  <Width>{width}</Width>
                </AttributeList>
              </{tag}>
            </Document>
            """;

        Assert.Equal((w, h), TechScreenWriter.ReadScreenSize(xml));
    }

    [Fact]
    public void ReadScreenSize_NotAScreen_Throws()
    {
        Assert.Throws<InvalidDataException>(() => TechScreenWriter.ReadScreenSize("no es xml"));
        Assert.Throws<InvalidDataException>(() => TechScreenWriter.ReadScreenSize("<Document><Hmi.TextGraphicList.TextList /></Document>"));
        Assert.Throws<InvalidDataException>(() => TechScreenWriter.ReadScreenSize("<Document><Hmi.Screen.Screen><AttributeList><Width>1920</Width><Height>10</Height></AttributeList></Hmi.Screen.Screen></Document>"));
    }

    [Fact]
    public void ReadScreenSize_GeneratedScreen_RoundTrips()
    {
        var project = WithStart();
        project.TechScreens.Style.ScreenWidth = 1920;
        project.TechScreens.Style.ScreenHeight = 965;
        var plan = TechScreens.Plan(project);

        Assert.Equal((1920, 965), TechScreenWriter.ReadScreenSize(TechScreenWriter.Write(project, plan, plan.Pages[0])));
    }

    [Fact]
    public void Resolution_IsSavedWithTheProject()
    {
        var project = WithStart();
        project.TechScreens.Style.ScreenHeight = 965;
        var back = Storage.FromJson<Project>(Storage.ToJson(project));
        Assert.Equal(965, back.TechScreens.Style.ScreenHeight);
        // Un proyecto guardado sin resolución sigue con la de antes.
        Assert.Equal(966, Storage.FromJson<TechScreenStyle>("{}").ScreenHeight);
    }

    [Fact]
    public void Clamp_StyleOutOfRange_AdjustsValues()
    {
        var project = WithStart();
        project.TechScreens.Style.RowHeight = 10;
        project.TechScreens.Style.LabelFontSize = 200;

        var style = TechScreens.Plan(project).Pages[0].Style;

        Assert.Equal((new TechScreenStyle().FaceplateHeight + 1, TechScreenStyle.MaxFontSize), (style.RowHeight, style.LabelFontSize));
    }

    [Fact]
    public void FromJson_NoStyle_UsesDefault()
    {
        // Un proyecto de antes de #68, con pantalla de inicio: se abre, y sus recuadros quedan sin pantalla.
        var project = Storage.FromJson<Project>("""{ "name": "X", "techScreens": { "referenceStarts": { "1": 7 } } }""");

        Assert.Equal(new TechScreenStyle().BoxBack, project.TechScreens.Style.BoxBack);
        Assert.Empty(project.TechScreens.BoxEdits);
    }
}
