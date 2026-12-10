// Pantallas de techs del HMI: reparte las features de cada referencia (y las reservas) en recuadros por Fixture,
// con una columna por Asset. Cada recuadro va en la pantalla que se le asigna (TechBoxPart.Page) y, dentro de ella,
// primero los movidos a mano y luego los demás en los huecos que queden; si no cabe, es un error. Los recuadros con
// el mismo número de features tienen el mismo tamaño.
// Calcula posiciones en píxeles de la pantalla (la resolución del estilo); la vista previa y el XML usan las mismas.
using System.Globalization;

namespace GstFitGenerator.Core;

// Una fila: el texto y el faceplate TechLayout de una feature o reserva.
public sealed record TechScreenRow(string Text, int Reference, int Technology, int Pointer, int MainPointer, int Left, int Top, int LabelWidth)
{
    public int FaceplateLeft => Left + LabelWidth + TechScreens.LabelGap;
}

public sealed record TechScreenBox(string Title, int Left, int Top, int Width, int Height, IReadOnlyList<TechScreenRow> Rows)
{
    // Para retocarlo: Fixture (o «RefN:tecnología» en reservas), parte y features de todo el Fixture.
    public string Key { get; init; } = "";
    public int Part { get; init; }
    public IReadOnlyList<string> FeatureIds { get; init; } = [];
    // Assets de esta parte, en orden: donde se puede partir.
    public IReadOnlyList<string> Assets { get; init; } = [];
    public int RowsPerColumn { get; init; }
    public bool IsManual { get; init; }
    // Tamaño en % y el estilo con sus letras, faceplates y filas ya escalados: con él se dibuja.
    public int Scale { get; init; } = 100;
    public TechScreenStyle Style { get; init; } = new();

    public int Right => Left + Width;
    public int Bottom => Top + Height;
}

// Un recuadro (o una parte de uno) y la pantalla que tiene asignada: la lista de qué va en cada pantalla.
public sealed record TechBoxSlot(int Reference, string Key, int Part, string Title, int Features, int? Page)
{
    public IReadOnlyList<string> FeatureIds { get; init; } = [];
    // Pantalla donde sale: la suya o, en una parte «(cont.)» sin pantalla, la de la primera parte.
    public int? ShownIn { get; init; }
}

public sealed class TechScreenPage
{
    // Número de la pantalla (1…24), como en Screen Names.
    public int Number { get; init; }
    // Referencia de la pantalla; 0 en las de reservas.
    public int Reference { get; init; }
    // Posición entre las pantallas de su referencia: 0 es la primera.
    public int Index { get; init; }
    public bool IsReserves => Reference == 0;
    // Estilo con el que se ha repartido; el XML y la vista previa lo usan para colores y letras.
    public TechScreenStyle Style { get; init; } = new();
    public List<TechScreenBox> Boxes { get; } = [];

    // Texto para la descripción de Screen Names cuando está vacía.
    public string DefaultDescription => IsReserves ? "Reservas" : $"Ref{Reference} Techs";
}

public sealed class TechScreenPlan
{
    public List<TechScreenPage> Pages { get; } = [];
    // Todos los recuadros y sus partes, con su pantalla (o ninguna), en orden de referencia.
    public List<TechBoxSlot> Slots { get; } = [];
    public List<string> Warnings { get; } = [];
    // Con errores no se pueden generar las pantallas.
    public List<string> Errors { get; } = [];

    public TechScreenPage? Find(int number) => Pages.FirstOrDefault(p => p.Number == number);

    // Pantalla anterior o siguiente de la misma referencia (o de reservas), por número, para los botones.
    public TechScreenPage? Neighbour(TechScreenPage page, int step)
    {
        var same = PagesOf(page.Reference).OrderBy(p => p.Number).ToList();
        var i = same.IndexOf(page) + step;
        return i >= 0 && i < same.Count ? same[i] : null;
    }

    public IEnumerable<TechScreenPage> PagesOf(int reference) => Pages.Where(p => p.Reference == reference);
}

public static class TechScreens
{
    public const int Padding = 8;
    public const int LabelGap = 6;
    public const int ColumnGap = 16;
    // Rejilla a la que se ajusta un recuadro movido a mano.
    public const int Grid = 8;

    public const string NoFixture = "Sin fixture";

    public static int RowsPerColumn(TechScreenStyle s) => Math.Max(1, (s.AreaBottom - s.AreaTop - s.TitleHeight - 2 * Padding) / s.RowHeight);

    // Estilo con los valores dentro de lo que se puede dibujar: letras de 8 a 30, filas más altas que el faceplate,
    // márgenes de 0 a 400.
    public static TechScreenStyle Clamp(TechScreenStyle style)
    {
        var s = new TechScreenStyle
        {
            BoxBack = style.BoxBack,
            BoxBorder = style.BoxBorder,
            TitleBack = style.TitleBack,
            TitleFore = style.TitleFore,
            LabelFore = style.LabelFore,
            ScreenWidth = Math.Clamp(style.ScreenWidth, TechScreenStyle.MinScreenSize, TechScreenStyle.MaxScreenSize),
            ScreenHeight = Math.Clamp(style.ScreenHeight, TechScreenStyle.MinScreenSize, TechScreenStyle.MaxScreenSize),
            TitleFontSize = Math.Clamp(style.TitleFontSize, TechScreenStyle.MinFontSize, TechScreenStyle.MaxFontSize),
            LabelFontSize = Math.Clamp(style.LabelFontSize, TechScreenStyle.MinFontSize, TechScreenStyle.MaxFontSize),
            BoxGap = Math.Clamp(style.BoxGap, 0, TechScreenStyle.MaxBoxGap),
            MarginLeft = Math.Clamp(style.MarginLeft, 0, TechScreenStyle.MaxMargin),
            MarginTop = Math.Clamp(style.MarginTop, 0, TechScreenStyle.MaxMargin),
            MarginRight = Math.Clamp(style.MarginRight, 0, TechScreenStyle.MaxMargin),
            MarginBottom = Math.Clamp(style.MarginBottom, 0, TechScreenStyle.MaxMargin),
            FaceplateWidth = Math.Clamp(style.FaceplateWidth, TechScreenStyle.MinFaceplateWidth, TechScreenStyle.MaxFaceplateWidth),
        };
        s.RowHeight = Math.Clamp(style.RowHeight, s.FaceplateHeight + 1, Math.Max(TechScreenStyle.MaxRowHeight, s.FaceplateHeight + 1));
        return s;
    }

    public const int MinScale = 40;
    public const int MaxScale = 200;

    // Estilo de un recuadro escalado: letras, faceplate y alto de fila en proporción; colores y lienzo, los mismos.
    public static TechScreenStyle Scaled(TechScreenStyle s, int percent)
    {
        if (percent == 100)
        {
            return s;
        }
        int Of(int value) => (int)Math.Round(value * percent / 100.0);
        var scaled = new TechScreenStyle
        {
            BoxBack = s.BoxBack,
            BoxBorder = s.BoxBorder,
            TitleBack = s.TitleBack,
            TitleFore = s.TitleFore,
            LabelFore = s.LabelFore,
            BoxGap = s.BoxGap,
            ScreenWidth = s.ScreenWidth,
            ScreenHeight = s.ScreenHeight,
            MarginLeft = s.MarginLeft,
            MarginTop = s.MarginTop,
            MarginRight = s.MarginRight,
            MarginBottom = s.MarginBottom,
            TitleFontSize = Math.Max(6, Of(s.TitleFontSize)),
            LabelFontSize = Math.Max(6, Of(s.LabelFontSize)),
            FaceplateWidth = Math.Max(10, Of(s.FaceplateWidth)),
        };
        scaled.RowHeight = Math.Max(scaled.FaceplateHeight + 1, Of(s.RowHeight));
        return scaled;
    }

    public static TechScreenPlan Plan(Project project)
    {
        var plan = new TechScreenPlan();
        var style = Clamp(project.TechScreens.Style);
        var chains = new List<(int Reference, string Name, List<Box> Boxes)>();
        foreach (var reference in project.References.OrderBy(r => r.Number))
        {
            chains.Add((reference.Number, $"Ref{reference.Number}", ApplyEdits(project, reference.Number, ReferenceBoxes(project, reference, plan), plan, style)));
        }
        chains.Add((0, L.T("Reservas"), ApplyEdits(project, 0, ReserveBoxes(project), plan, style)));

        // Mismo número de features (y mismo tamaño %), mismo tamaño: el del mayor de ellos.
        var sizes = chains.SelectMany(c => c.Boxes)
            .GroupBy(b => (Features(b), ScaleOf(b)))
            .ToDictionary(g => g.Key, g => (W: g.Max(b => NaturalSize(b, style).W), H: g.Max(b => NaturalSize(b, style).H)));

        var byPage = new SortedDictionary<int, List<(int Reference, Box Box)>>();
        foreach (var (reference, name, boxes) in chains)
        {
            var unassigned = new List<string>();
            int? first = null;
            foreach (var box in boxes)
            {
                if (box.Part == 0)
                {
                    first = box.Placement?.Page;
                }
                var shownIn = box.Placement?.Page ?? (box.Part > 0 ? first : null);
                plan.Slots.Add(new TechBoxSlot(reference, box.Key, box.Part, box.Title, Features(box), box.Placement?.Page)
                {
                    FeatureIds = box.FeatureIds,
                    ShownIn = shownIn,
                });
                if (shownIn is not int number)
                {
                    unassigned.Add(box.Title);
                    continue;
                }
                if (number < 1 || number > Screen.Count)
                {
                    plan.Errors.Add(L.T("{0}: «{1}» va en la pantalla {2} y solo hay de la 1 a la {3}.", name, box.Title, number, Screen.Count));
                    continue;
                }
                if (!byPage.TryGetValue(number, out var list))
                {
                    byPage[number] = list = [];
                }
                list.Add((reference, box));
            }
            if (unassigned.Count > 0)
            {
                plan.Warnings.Add(L.T("{0}: {1} recuadro(s) sin pantalla, no salen: {2}.", name, unassigned.Count, string.Join(", ", unassigned)));
            }
        }

        var perReference = new Dictionary<int, int>();
        foreach (var (number, items) in byPage)
        {
            var references = items.Select(i => i.Reference).Distinct().ToList();
            if (references.Count > 1)
            {
                plan.Errors.Add(L.T("Pantalla {0}: tiene recuadros de {1}; cada pantalla es de una sola referencia.", number,
                    string.Join(", ", references.Select(r => r == 0 ? L.T("Reservas") : $"Ref{r}"))));
            }
            var reference = references[0];
            var index = perReference.GetValueOrDefault(reference);
            perReference[reference] = index + 1;
            var page = new TechScreenPage { Number = number, Reference = reference, Index = index, Style = style };
            page.Boxes.AddRange(Fit(items.Select(i => i.Box).ToList(), style, sizes, number, plan));
            plan.Pages.Add(page);
        }
        return plan;
    }

    // Rellena la descripción de Screen Names de las pantallas usadas que no la tienen. True si ha cambiado algo.
    public static bool FillDescriptions(Project project, TechScreenPlan plan)
    {
        var changed = false;
        foreach (var page in plan.Pages)
        {
            var screen = project.Screens[page.Number - 1];
            if (screen.Description.Length == 0)
            {
                screen.Description = page.DefaultDescription;
                changed = true;
            }
        }
        return changed;
    }

    // ---------------------------------------------------------------- recuadros

    // Recuadro antes de colocarlo: título y sus grupos (cada Asset, o la tecnología en las reservas) con sus filas
    // en orden. Las columnas se forman al colocarlo, según el sitio que haya. Placement: el retoque de esta parte.
    private sealed record Box(string Title, List<Group> Groups)
    {
        public string Key { get; init; } = "";
        public int Part { get; init; }
        public List<string> FeatureIds { get; init; } = [];
        public TechBoxPart? Placement { get; init; }
    }

    private sealed record Group(string Asset, List<Item> Items);

    private sealed record Item(string Text, int Reference, int Technology, int Pointer, int MainPointer);

    // Un recuadro por Fixture en el orden de la lista; dentro, un grupo por Asset ordenados por nombre y las filas
    // por Main Pointer. La feature sale una sola vez, en su primer Fixture.
    private static List<Box> ReferenceBoxes(Project project, Reference reference, TechScreenPlan plan)
    {
        var shortNames = project.TechScreens;
        var rows = Layout.Rows(project, reference).Where(r => r.Technology != 0 && !r.Feature.IsReserve).ToList();
        var withoutFixture = rows.Count(r => r.Feature.Fixtures.Count == 0);
        if (withoutFixture > 0)
        {
            plan.Warnings.Add(L.T("Ref{0}: {1} features sin fixture van al recuadro «{2}».", reference.Number, withoutFixture, NoFixture));
        }
        var boxes = new List<Box>();
        foreach (var fixture in rows.GroupBy(r => r.Feature.Fixtures.FirstOrDefault()?.Fixture ?? "").OrderBy(g => g.Min(r => r.MainPointer)))
        {
            var title = fixture.Key.Length > 0 ? shortNames.ShortName(fixture.Key) : NoFixture;
            var groups = fixture
                .GroupBy(r => r.Feature.Fixtures.FirstOrDefault()?.LayoutName ?? "")
                .OrderBy(g => g.Key, NaturalComparer.Instance)
                .Select(asset => new Group(asset.Key, asset.OrderBy(r => r.MainPointer)
                    .Select(r => new Item(RowText(shortNames, asset.Key, r.Feature.ClientReference), reference.Number, r.Technology, r.Pointer, r.MainPointer))
                    .ToList()))
                .ToList();
            boxes.Add(new Box(title, groups) { Key = fixture.Key, FeatureIds = fixture.Select(r => r.Feature.Id).ToList() });
        }
        return boxes;
    }

    private static string RowText(TechScreenSettings settings, string asset, string client) =>
        asset.Length > 0 ? $"{settings.ShortName(asset)} - {client}" : client;

    // Un recuadro por referencia y tecnología con sus reservas; el texto es «Tecnología - Pointer».
    private static List<Box> ReserveBoxes(Project project)
    {
        var boxes = new List<Box>();
        foreach (var reference in project.References.OrderBy(r => r.Number))
        {
            foreach (var tech in Layout.Rows(project, reference).Where(r => r.Feature.IsReserve && r.Technology != 0).GroupBy(r => r.Technology).OrderBy(g => g.Key))
            {
                var name = project.TechnologyName(tech.Key);
                var items = tech.OrderBy(r => r.Pointer)
                    .Select(r => new Item(string.Create(CultureInfo.InvariantCulture, $"{name} - {r.Pointer}"), reference.Number, r.Technology, r.Pointer, r.MainPointer))
                    .ToList();
                boxes.Add(new Box($"Ref{reference.Number} · {name}", [new Group("", items)])
                {
                    Key = string.Create(CultureInfo.InvariantCulture, $"Ref{reference.Number}:{tech.Key}"),
                    FeatureIds = tech.Select(r => r.Feature.Id).ToList(),
                });
            }
        }
        return boxes;
    }

    // Busca el retoque de cada recuadro (por Fixture o, si cambió de nombre, por sus features), lo parte donde diga
    // el retoque y, si es más ancho que la pantalla, también solo. Cada parte lleva su colocación a mano, si la tiene.
    private static List<Box> ApplyEdits(Project project, int chain, List<Box> boxes, TechScreenPlan plan, TechScreenStyle s)
    {
        var edits = project.TechScreens.BoxEdits.Where(e => e.Reference == chain).ToList();
        var byBox = new Dictionary<Box, TechBoxEdit>();
        foreach (var box in boxes)
        {
            if (edits.FirstOrDefault(e => e.Key == box.Key) is { } edit)
            {
                byBox[box] = edit;
                edits.Remove(edit);
            }
        }
        // Un retoque sin su Fixture pasa al recuadro sin retoque que comparta con él al menos la mitad de las features.
        foreach (var edit in edits.ToList())
        {
            var ids = edit.FeatureIds.ToHashSet();
            var match = boxes.Where(b => !byBox.ContainsKey(b))
                .Select(b => (Box: b, Shared: b.FeatureIds.Count(ids.Contains)))
                .Where(x => x.Shared > 0 && x.Shared * 2 >= ids.Count)
                .OrderByDescending(x => x.Shared)
                .Select(x => x.Box)
                .FirstOrDefault();
            if (match is not null)
            {
                byBox[match] = edit;
                edits.Remove(edit);
            }
        }
        foreach (var edit in edits)
        {
            plan.Warnings.Add(L.T("{0}: los retoques de «{1}» ya no corresponden a ningún recuadro y no se aplican.", chain == 0 ? L.T("Reservas") : $"Ref{chain}", edit.Key));
        }

        var result = new List<Box>();
        foreach (var box in boxes)
        {
            var edit = byBox.GetValueOrDefault(box);
            var parts = new List<List<Group>>();
            foreach (var group in box.Groups)
            {
                if (parts.Count == 0 || (edit?.SplitBefore.Contains(group.Asset) ?? false))
                {
                    parts.Add([]);
                }
                parts[^1].Add(group);
            }
            var index = 0;
            foreach (var part in parts.SelectMany(p => SplitWide(p, s)))
            {
                var current = index;
                result.Add(box with
                {
                    Title = current == 0 ? box.Title : $"{box.Title} (cont.)",
                    Groups = part,
                    Part = current,
                    Placement = edit?.Parts.FirstOrDefault(p => p.Part == current),
                });
                index++;
            }
        }
        return result;
    }

    // Columnas de un recuadro con un máximo de filas por columna: un grupo largo se reparte en varias columnas de
    // alto parecido, una al lado de otra.
    private static List<List<Item>> Columns(Box box, int maxRows) =>
        box.Groups.SelectMany(group =>
        {
            var count = (group.Items.Count + maxRows - 1) / maxRows;
            var perColumn = (group.Items.Count + count - 1) / count;
            return group.Items.Chunk(perColumn).Select(c => c.ToList());
        }).ToList();

    // Grupos de un recuadro más ancho que la pantalla, con las columnas más altas posibles, partidos en varios.
    // Se parte entre grupos; un grupo no se parte.
    private static IEnumerable<List<Group>> SplitWide(List<Group> groups, TechScreenStyle s)
    {
        var current = new List<Group>();
        foreach (var group in groups)
        {
            if (current.Count > 0 && Width(Columns(new Box("", [.. current, group]), RowsPerColumn(s)), s) > s.AreaRight - s.AreaLeft)
            {
                yield return current;
                current = [];
            }
            current.Add(group);
        }
        if (current.Count > 0)
        {
            yield return current;
        }
    }

    private static int LabelWidth(List<Item> column, TechScreenStyle s) => Math.Max(60, column.Max(i => i.Text.Length) * s.CharWidth + 6);

    private static int ColumnWidth(List<Item> column, TechScreenStyle s) => LabelWidth(column, s) + LabelGap + s.FaceplateWidth;

    private static int Width(List<List<Item>> columns, TechScreenStyle s) =>
        2 * Padding + columns.Sum(c => ColumnWidth(c, s)) + ColumnGap * (columns.Count - 1);

    private static int Height(List<List<Item>> columns, TechScreenStyle s) =>
        s.TitleHeight + 2 * Padding + columns.Max(c => c.Count) * s.RowHeight - (s.RowHeight - s.FaceplateHeight);

    // ---------------------------------------------------------------- colocación

    private sealed record Rect(int Left, int Top, int Width, int Height)
    {
        public int Right => Left + Width;
        public int Bottom => Top + Height;
    }

    // Coloca los recuadros de una pantalla: primero los movidos a mano a su sitio y luego los demás, en orden, cada
    // uno en el hueco libre más arriba (y luego más a la izquierda). El que no cabe es un error: se deja en la esquina
    // del lienzo para que se vea en la vista previa.
    private static List<TechScreenBox> Fit(List<Box> boxes, TechScreenStyle s, Dictionary<(int, int), (int W, int H)> sizes, int number, TechScreenPlan plan)
    {
        var placed = new List<TechScreenBox>();
        foreach (var box in boxes.Where(b => b.Placement is { Left: not null, Top: not null }))
        {
            var p = box.Placement!;
            placed.Add(Place(box, Columns(box, Rows(box, s)), p.Left!.Value, p.Top!.Value, StyleOf(box, s), manual: true, sizes[(Features(box), ScaleOf(box))]));
        }
        foreach (var box in boxes.Where(b => b.Placement?.Left is null || b.Placement.Top is null))
        {
            var size = sizes[(Features(box), ScaleOf(box))];
            var spot = FindSpot(placed.Select(Of).ToList(), size.W, size.H, s);
            if (spot is null)
            {
                plan.Errors.Add(L.T("Pantalla {0}: «{1}» no cabe ({2} × {3}). Llévalo a otra pantalla o haz sitio.", number, box.Title, size.W, size.H));
            }
            placed.Add(Place(box, Columns(box, Rows(box, s)), spot?.Left ?? s.AreaLeft, spot?.Top ?? s.AreaTop, StyleOf(box, s), manual: false, size));
        }

        foreach (var box in placed.Where(b => b.IsManual))
        {
            if (box.Left < s.AreaLeft || box.Top < s.AreaTop || box.Right > s.AreaRight || box.Bottom > s.AreaBottom)
            {
                plan.Warnings.Add(L.T("Pantalla {0}: «{1}» se sale del lienzo.", number, box.Title));
            }
            foreach (var other in placed.Where(o => o != box && Overlaps(Of(o), Of(box), 0)))
            {
                plan.Warnings.Add(L.T("Pantalla {0}: «{1}» pisa a «{2}».", number, box.Title, other.Title));
            }
        }
        return placed;
    }

    private static Rect Of(TechScreenBox b) => new(b.Left, b.Top, b.Width, b.Height);

    // Estilo del recuadro: el de la pantalla, escalado si el retoque le da otro tamaño.
    private static TechScreenStyle StyleOf(Box box, TechScreenStyle s) =>
        box.Placement?.Scale is int scale ? Scaled(s, Math.Clamp(scale, MinScale, MaxScale)) : s;

    // Filas por columna del recuadro: las del retoque o las que quepan.
    private static int Rows(Box box, TechScreenStyle s) => box.Placement?.RowsPerColumn is int r and > 0 ? r : RowsPerColumn(StyleOf(box, s));

    // Features del recuadro (filas) y su tamaño %: los recuadros con los mismos tienen el mismo tamaño.
    private static int Features(Box box) => box.Groups.Sum(g => g.Items.Count);

    private static int ScaleOf(Box box) => box.Placement?.Scale is int scale ? Math.Clamp(scale, MinScale, MaxScale) : 100;

    // Tamaño del recuadro con sus columnas (las del retoque o las más altas que quepan).
    private static (int W, int H) NaturalSize(Box box, TechScreenStyle s)
    {
        var columns = Columns(box, Rows(box, s));
        var bs = StyleOf(box, s);
        return (Width(columns, bs), Height(columns, bs));
    }

    // Hueco libre más arriba y más a la izquierda para un recuadro de w x h. Se prueban la esquina de la zona y,
    // por cada recuadro ya colocado, a su derecha y debajo.
    private static Rect? FindSpot(List<Rect> taken, int w, int h, TechScreenStyle s)
    {
        var gap = s.BoxGap;
        var candidates = new List<(int X, int Y)> { (s.AreaLeft, s.AreaTop) };
        foreach (var r in taken)
        {
            candidates.Add((r.Right + gap, r.Top));
            candidates.Add((r.Left, r.Bottom + gap));
            candidates.Add((s.AreaLeft, r.Bottom + gap));
        }
        foreach (var (x, y) in candidates.Distinct().OrderBy(c => c.Y).ThenBy(c => c.X))
        {
            var spot = new Rect(x, y, w, h);
            if (spot.Left >= s.AreaLeft && spot.Top >= s.AreaTop && spot.Right <= s.AreaRight && spot.Bottom <= s.AreaBottom
                && !taken.Any(t => Overlaps(t, spot, gap)))
            {
                return spot;
            }
        }
        return null;
    }

    private static bool Overlaps(Rect a, Rect b, int gap) =>
        a.Left < b.Right + gap && b.Left < a.Right + gap && a.Top < b.Bottom + gap && b.Top < a.Bottom + gap;

    // size: tamaño del recuadro, si es mayor que el de sus columnas (el de los que tienen sus mismas features).
    private static TechScreenBox Place(Box box, List<List<Item>> columns, int left, int top, TechScreenStyle s, bool manual, (int W, int H)? size = null)
    {
        var rows = new List<TechScreenRow>();
        var x = left + Padding;
        foreach (var column in columns)
        {
            var labelWidth = LabelWidth(column, s);
            var y = top + s.TitleHeight + Padding;
            foreach (var item in column)
            {
                rows.Add(new TechScreenRow(item.Text, item.Reference, item.Technology, item.Pointer, item.MainPointer, x, y, labelWidth));
                y += s.RowHeight;
            }
            x += labelWidth + LabelGap + s.FaceplateWidth + ColumnGap;
        }
        return new TechScreenBox(box.Title, left, top, Math.Max(Width(columns, s), size?.W ?? 0), Math.Max(Height(columns, s), size?.H ?? 0), rows)
        {
            Key = box.Key,
            Part = box.Part,
            FeatureIds = box.FeatureIds,
            Assets = box.Groups.Select(g => g.Asset).ToList(),
            RowsPerColumn = columns.Max(c => c.Count),
            IsManual = manual,
            Scale = box.Placement?.Scale is int scale ? Math.Clamp(scale, MinScale, MaxScale) : 100,
            Style = s,
        };
    }
}

// Retoques de los recuadros: pantalla, mover, filas por columna, tamaño, partir y volver a automático. La referencia
// del retoque es la del recuadro (0 en las reservas).
public static class TechScreenEdits
{
    public static TechBoxEdit EditOf(Project project, int chain, string key, IReadOnlyList<string> featureIds)
    {
        var edits = project.TechScreens.BoxEdits;
        var edit = edits.FirstOrDefault(e => e.Reference == chain && e.Key == key);
        if (edit is null)
        {
            // Si el Fixture cambió de nombre, el retoque que tenía sigue siendo el suyo.
            var ids = featureIds.ToHashSet();
            edit = edits.FirstOrDefault(e => e.Reference == chain && e.FeatureIds.Any(ids.Contains) && e.FeatureIds.Count(ids.Contains) * 2 >= e.FeatureIds.Count);
            if (edit is null)
            {
                edit = new TechBoxEdit { Reference = chain };
                edits.Add(edit);
            }
        }
        edit.Key = key;
        edit.FeatureIds = [.. featureIds];
        return edit;
    }

    public static TechBoxEdit EditOf(Project project, TechScreenPage page, TechScreenBox box) => EditOf(project, page.Reference, box.Key, box.FeatureIds);

    public static TechBoxPart PartOf(TechBoxEdit edit, int part)
    {
        var p = edit.Parts.FirstOrDefault(x => x.Part == part);
        if (p is null)
        {
            p = new TechBoxPart { Part = part };
            edit.Parts.Add(p);
        }
        return p;
    }

    // Pantalla (1…24) de un recuadro o de una parte; null: la parte 0 deja de salir y las demás van con la parte 0.
    // En la pantalla nueva busca hueco solo.
    public static void Assign(Project project, TechBoxSlot slot, int? page)
    {
        var p = PartOf(EditOf(project, slot.Reference, slot.Key, slot.FeatureIds), slot.Part);
        p.Page = page;
        p.Left = null;
        p.Top = null;
    }

    public static void ToScreen(Project project, TechScreenPage page, TechScreenBox box, int? number)
    {
        var p = PartOf(EditOf(project, page, box), box.Part);
        p.Page = number;
        p.Left = null;
        p.Top = null;
    }

    // Lo deja en (left, top) de su pantalla, ajustado a la rejilla, con las columnas que tiene ahora.
    public static void Move(Project project, TechScreenPage page, TechScreenBox box, int left, int top)
    {
        var p = PartOf(EditOf(project, page, box), box.Part);
        p.Page = page.Number;
        p.Left = Snap(left);
        p.Top = Snap(top);
        p.RowsPerColumn ??= box.RowsPerColumn;
    }

    // Filas por columna; null vuelve a las que quepan. Se queda en su pantalla y en su sitio.
    public static void SetRows(Project project, TechScreenPage page, TechScreenBox box, int? rows)
    {
        var p = PartOf(EditOf(project, page, box), box.Part);
        p.RowsPerColumn = rows is > 0 ? rows : null;
        p.Page ??= page.Number;
        p.Left ??= box.Left;
        p.Top ??= box.Top;
    }

    // Parte el recuadro antes de un Asset: ese Asset y los siguientes van a otra parte «(cont.)», en la misma pantalla
    // hasta que se le dé otra. Las partes que vienen detrás pierden sus retoques.
    public static void Split(Project project, TechScreenPage page, TechScreenBox box, string asset)
    {
        var edit = EditOf(project, page, box);
        if (!edit.SplitBefore.Contains(asset))
        {
            edit.SplitBefore.Add(asset);
        }
        edit.Parts.RemoveAll(p => p.Part > box.Part);
        PartOf(edit, box.Part).Page ??= page.Number;
    }

    // Tamaño del recuadro en % (40 a 200). Se queda en su pantalla, en su sitio y con sus columnas.
    public static void Resize(Project project, TechScreenPage page, TechScreenBox box, int percent)
    {
        var p = PartOf(EditOf(project, page, box), box.Part);
        var scale = Math.Clamp(percent, TechScreens.MinScale, TechScreens.MaxScale);
        p.Scale = scale == 100 ? null : scale;
        p.Page ??= page.Number;
        p.Left ??= box.Left;
        p.Top ??= box.Top;
        p.RowsPerColumn ??= box.RowsPerColumn;
    }

    // Quita los retoques del recuadro (posición, filas, tamaño y partes) pero no su pantalla: vuelve a colocarse solo
    // en ella.
    public static void Reset(Project project, TechScreenPage page, TechScreenBox box) =>
        Clear(EditOf(project, page, box), page.Number);

    public static void ResetAll(Project project)
    {
        foreach (var edit in project.TechScreens.BoxEdits)
        {
            Clear(edit, null);
        }
        project.TechScreens.BoxEdits.RemoveAll(e => e.Parts.Count == 0);
    }

    private static void Clear(TechBoxEdit edit, int? page)
    {
        var first = edit.Parts.FirstOrDefault(p => p.Part == 0)?.Page ?? page;
        edit.SplitBefore.Clear();
        edit.Parts.Clear();
        if (first is int number)
        {
            edit.Parts.Add(new TechBoxPart { Part = 0, Page = number });
        }
    }

    public static int Snap(int value) => (int)Math.Round(value / (double)TechScreens.Grid) * TechScreens.Grid;
}

// Orden por nombre con los números en su orden: 5000R2 antes que 5000R10.
public sealed class NaturalComparer : IComparer<string>
{
    public static readonly NaturalComparer Instance = new();

    public int Compare(string? a, string? b)
    {
        a ??= "";
        b ??= "";
        int i = 0, j = 0;
        while (i < a.Length && j < b.Length)
        {
            if (char.IsAsciiDigit(a[i]) && char.IsAsciiDigit(b[j]))
            {
                var si = i;
                var sj = j;
                while (i < a.Length && char.IsAsciiDigit(a[i]))
                {
                    i++;
                }
                while (j < b.Length && char.IsAsciiDigit(b[j]))
                {
                    j++;
                }
                var na = a[si..i].TrimStart('0');
                var nb = b[sj..j].TrimStart('0');
                var c = na.Length != nb.Length ? na.Length.CompareTo(nb.Length) : string.CompareOrdinal(na, nb);
                if (c != 0)
                {
                    return c;
                }
            }
            else
            {
                var c = char.ToUpperInvariant(a[i]).CompareTo(char.ToUpperInvariant(b[j]));
                if (c != 0)
                {
                    return c;
                }
                i++;
                j++;
            }
        }
        return (a.Length - i).CompareTo(b.Length - j);
    }
}
