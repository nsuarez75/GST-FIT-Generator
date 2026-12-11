using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using GstFitGenerator.Core;

namespace GstFitGenerator.App.ViewModels;

// Pantallas de techs: en qué pantalla va cada recuadro (Fixture de una referencia, o reservas), nombres cortos de
// Fixtures y Assets, avisos y errores del reparto y vista previa de cada pantalla.
public sealed partial class TechScreensViewModel : EditableViewModel
{
    public ObservableCollection<TechSlotRowViewModel> Slots { get; } = [];
    public ObservableCollection<ShortNameRowViewModel> ShortNames { get; } = [];
    public ObservableCollection<string> Warnings { get; } = [];
    public ObservableCollection<string> Errors { get; } = [];
    public ObservableCollection<TechPageOption> Pages { get; } = [];

    [ObservableProperty]
    public partial TechPageOption? SelectedPage { get; set; }

    [ObservableProperty]
    public partial bool HasPages { get; set; }

    [ObservableProperty]
    public partial bool HasWarnings { get; set; }

    [ObservableProperty]
    public partial bool HasErrors { get; set; }

    private readonly IDialogs _dialogs;

    public TechScreensViewModel(Session session, IDialogs dialogs) : base(session)
    {
        _dialogs = dialogs;
        var project = session.Project;

        // Solo los Fixtures y Assets que salen en las pantallas: los del primer grupo de cada feature con tecnología.
        var uses = project.References
            .SelectMany(r => Layout.Rows(project, r))
            .Where(r => r.Technology != 0 && !r.Feature.IsReserve && r.Feature.Fixtures.Count > 0)
            .Select(r => r.Feature.Fixtures[0])
            .ToList();
        foreach (var name in uses.Select(u => u.Fixture).Where(n => n.Length > 0).Distinct().Order(NaturalComparer.Instance))
        {
            ShortNames.Add(new ShortNameRowViewModel(session, "Fixture", name, Refresh));
        }
        foreach (var name in uses.Select(u => u.LayoutName).Where(n => n.Length > 0).Distinct().Order(NaturalComparer.Instance))
        {
            ShortNames.Add(new ShortNameRowViewModel(session, "Asset", name, Refresh));
        }
        Colors =
        [
            new(session, L.T("Fondo del recuadro"), s => s.BoxBack, (s, v) => s.BoxBack = v, Refresh),
            new(session, L.T("Borde del recuadro"), s => s.BoxBorder, (s, v) => s.BoxBorder = v, Refresh),
            new(session, L.T("Franja del título"), s => s.TitleBack, (s, v) => s.TitleBack = v, Refresh),
            new(session, L.T("Texto del título"), s => s.TitleFore, (s, v) => s.TitleFore = v, Refresh),
            new(session, L.T("Texto de las filas"), s => s.LabelFore, (s, v) => s.LabelFore = v, Refresh),
        ];
        Refresh();
    }

    // ---------------------------------------------------------------- estilo

    private TechScreenStyle Style => Session.Project.TechScreens.Style;

    public IReadOnlyList<StyleColorViewModel> Colors { get; }

    public int MinFontSize => TechScreenStyle.MinFontSize;
    public int MaxFontSize => TechScreenStyle.MaxFontSize;
    public int MinRowHeight => TechScreens.Clamp(Style).FaceplateHeight + 1;
    public int MaxRowHeight => TechScreenStyle.MaxRowHeight;
    public int MaxBoxGap => TechScreenStyle.MaxBoxGap;

    public decimal TitleFontSize
    {
        get => Style.TitleFontSize;
        set => EditStyle(Style.TitleFontSize, value, (s, v) => s.TitleFontSize = v);
    }

    public decimal LabelFontSize
    {
        get => Style.LabelFontSize;
        set => EditStyle(Style.LabelFontSize, value, (s, v) => s.LabelFontSize = v);
    }

    public decimal RowHeight
    {
        get => Style.RowHeight;
        set => EditStyle(Style.RowHeight, value, (s, v) => s.RowHeight = v);
    }

    public decimal BoxGap
    {
        get => Style.BoxGap;
        set => EditStyle(Style.BoxGap, value, (s, v) => s.BoxGap = v);
    }

    public int MinScreenSize => TechScreenStyle.MinScreenSize;
    public int MaxScreenSize => TechScreenStyle.MaxScreenSize;

    // Tamaño de las pantallas del HMI: el de las del panel en TIA (su plantilla de pantallas).
    public decimal ScreenWidth
    {
        get => Style.ScreenWidth;
        set => EditStyle(Style.ScreenWidth, value, (s, v) => s.ScreenWidth = v);
    }

    public decimal ScreenHeight
    {
        get => Style.ScreenHeight;
        set => EditStyle(Style.ScreenHeight, value, (s, v) => s.ScreenHeight = v);
    }

    public static readonly FileFilter XmlFilter = new("XML", ".xml");

    // Toma el tamaño de una pantalla (o de la plantilla) del panel exportada de TIA (#74): aunque la resolución
    // del HMI sea la misma, el tamaño de las pantallas cambia de un proyecto a otro.
    [CommunityToolkit.Mvvm.Input.RelayCommand]
    private async Task ReadScreenSize()
    {
        var path = await _dialogs.OpenFile(L.T("Leer tamaño de pantalla"), XmlFilter);
        if (path is null)
        {
            return;
        }
        int width, height;
        try
        {
            (width, height) = TechScreenWriter.ReadScreenSize(File.ReadAllText(path));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            await _dialogs.Message(L.T("Leer tamaño de pantalla"), e.Message);
            return;
        }
        Session.Change("tech-screen-size", () =>
        {
            Style.ScreenWidth = width;
            Style.ScreenHeight = height;
        });
        OnPropertyChanged(nameof(ScreenWidth));
        OnPropertyChanged(nameof(ScreenHeight));
        Refresh();
    }

    public int MaxMargin => TechScreenStyle.MaxMargin;
    public int MinFaceplateWidth => TechScreenStyle.MinFaceplateWidth;
    public int MaxFaceplateWidth => TechScreenStyle.MaxFaceplateWidth;

    public decimal MarginLeft
    {
        get => Style.MarginLeft;
        set => EditStyle(Style.MarginLeft, value, (s, v) => s.MarginLeft = v);
    }

    public decimal MarginTop
    {
        get => Style.MarginTop;
        set => EditStyle(Style.MarginTop, value, (s, v) => s.MarginTop = v);
    }

    public decimal MarginRight
    {
        get => Style.MarginRight;
        set => EditStyle(Style.MarginRight, value, (s, v) => s.MarginRight = v);
    }

    public decimal MarginBottom
    {
        get => Style.MarginBottom;
        set => EditStyle(Style.MarginBottom, value, (s, v) => s.MarginBottom = v);
    }

    // Ancho del faceplate; el alto sale de la proporción del TechLayout.
    public decimal FaceplateWidth
    {
        get => Style.FaceplateWidth;
        set
        {
            EditStyle(Style.FaceplateWidth, value, (s, v) => s.FaceplateWidth = v);
            OnPropertyChanged(nameof(FaceplateSize));
            OnPropertyChanged(nameof(MinRowHeight));
        }
    }

    public string FaceplateSize => $"{TechScreens.Clamp(Style).FaceplateWidth} × {TechScreens.Clamp(Style).FaceplateHeight}";

    private void EditStyle(int current, decimal value, Action<TechScreenStyle, int> set, [System.Runtime.CompilerServices.CallerMemberName] string? property = null)
    {
        if (Edit(current, (int)value, v => set(Style, v), property))
        {
            Refresh();
        }
    }

    [CommunityToolkit.Mvvm.Input.RelayCommand]
    private void ResetStyle()
    {
        // El tamaño de pantalla es el del panel, no un gusto: se conserva.
        Session.Change("tech-style-reset", () => Session.Project.TechScreens.Style = new()
        {
            ScreenWidth = Style.ScreenWidth,
            ScreenHeight = Style.ScreenHeight,
        });
        OnPropertyChanged(nameof(TitleFontSize));
        OnPropertyChanged(nameof(LabelFontSize));
        OnPropertyChanged(nameof(RowHeight));
        OnPropertyChanged(nameof(BoxGap));
        OnPropertyChanged(nameof(MarginLeft));
        OnPropertyChanged(nameof(MarginTop));
        OnPropertyChanged(nameof(MarginRight));
        OnPropertyChanged(nameof(MarginBottom));
        OnPropertyChanged(nameof(FaceplateWidth));
        OnPropertyChanged(nameof(FaceplateSize));
        OnPropertyChanged(nameof(MinRowHeight));
        foreach (var color in Colors)
        {
            color.Refresh();
        }
        Refresh();
    }

    // ---------------------------------------------------------------- recuadro seleccionado

    // El recuadro elegido en la vista previa: se busca por su referencia de pantallas, Fixture y parte, para no
    // perderlo cuando el reparto se rehace (o cambia de pantalla).
    private (int Reference, string Key, int Part)? _selectedBox;

    // Mientras se cambia el recuadro elegido, los controles del panel se rellenan de nuevo y algunos (el desplegable
    // de pantalla al cambiar su lista) devuelven su valor anterior: eso no es un retoque y se ignora.
    private bool _selecting;

    [ObservableProperty]
    public partial TechScreenBox? SelectedBox { get; set; }

    public bool HasSelectedBox => SelectedBox is not null;

    private TechScreenPage? BoxPage => SelectedPage?.Page;

    public string SelectedBoxTitle => SelectedBox?.Title ?? "";

    // «—» (no sale) y las pantallas 01…24.
    public IReadOnlyList<string> BoxScreenOptions { get; } = TechSlotRowViewModel.ScreenOptions(L.T("—"));

    public int BoxScreenIndex
    {
        get => BoxPage?.Number ?? -1;
        set
        {
            if (!_selecting && BoxPage is { } page && SelectedBox is { } box && value >= 0 && value != page.Number)
            {
                EditBox("tech-box-screen", () => TechScreenEdits.ToScreen(Session.Project, page, box, value == 0 ? null : value));
            }
        }
    }

    public decimal? BoxLeft
    {
        get => SelectedBox?.Left;
        set
        {
            if (!_selecting && value is decimal left && SelectedBox is { } box && (int)left != box.Left)
            {
                OnBoxDragged(box, (int)left, box.Top);
            }
        }
    }

    public decimal? BoxTop
    {
        get => SelectedBox?.Top;
        set
        {
            if (!_selecting && value is decimal top && SelectedBox is { } box && (int)top != box.Top)
            {
                OnBoxDragged(box, box.Left, (int)top);
            }
        }
    }

    // Filas por columna del recuadro; vacío, las que quepan.
    public decimal? BoxRows
    {
        get => SelectedBox is { } box && ManualRows(box) is int rows ? rows : null;
        set
        {
            if (!_selecting && BoxPage is { } page && SelectedBox is { } box && (int?)value != ManualRows(box))
            {
                EditBox("tech-box-rows", () => TechScreenEdits.SetRows(Session.Project, page, box, (int?)value));
            }
        }
    }

    public int BoxRowsHint => SelectedBox?.RowsPerColumn ?? 0;

    public int MinScale => TechScreens.MinScale;
    public int MaxScale => TechScreens.MaxScale;

    // Tamaño del recuadro en %: también se cambia arrastrando su esquina en la vista previa.
    public decimal BoxScale
    {
        get => SelectedBox?.Scale ?? 100;
        set
        {
            if (!_selecting && SelectedBox is { } box && (int)value != box.Scale)
            {
                OnBoxResized(box, (int)value);
            }
        }
    }

    public void OnBoxResized(TechScreenBox box, int percent)
    {
        if (BoxPage is { } page)
        {
            _selectedBox = (page.Reference, box.Key, box.Part);
            EditBox("tech-box-scale", () => TechScreenEdits.Resize(Session.Project, page, box, percent));
        }
    }

    private int? ManualRows(TechScreenBox box) =>
        Session.Project.TechScreens.BoxEdits.FirstOrDefault(e => e.Reference == BoxPage?.Reference && e.Key == box.Key)?
            .Parts.FirstOrDefault(p => p.Part == box.Part)?.RowsPerColumn;

    // Assets por los que se puede partir: todos menos el primero.
    public IReadOnlyList<string> SplitOptions => SelectedBox?.Assets.Skip(1).Where(a => a.Length > 0).ToList() ?? [];

    public bool CanSplit => SplitOptions.Count > 0;

    [ObservableProperty]
    public partial string? SplitAsset { get; set; }

    // Clic en un recuadro de la vista previa.
    public void OnBoxClicked(TechScreenBox? box)
    {
        _selectedBox = box is null || BoxPage is null ? null : (BoxPage.Reference, box.Key, box.Part);
        SelectBox(box);
    }

    // Recuadro arrastrado (o X/Y escritos) en la pantalla que se está viendo.
    public void OnBoxDragged(TechScreenBox box, int left, int top)
    {
        if (BoxPage is { } page)
        {
            _selectedBox = (page.Reference, box.Key, box.Part);
            EditBox("tech-box-move", () => TechScreenEdits.Move(Session.Project, page, box, left, top));
        }
    }

    [CommunityToolkit.Mvvm.Input.RelayCommand]
    private void Split()
    {
        if (BoxPage is { } page && SelectedBox is { } box && SplitAsset is { } asset)
        {
            EditBox("tech-box-split", () => TechScreenEdits.Split(Session.Project, page, box, asset));
        }
    }

    [CommunityToolkit.Mvvm.Input.RelayCommand]
    private void ResetBox()
    {
        if (BoxPage is { } page && SelectedBox is { } box)
        {
            EditBox("tech-box-reset", () => TechScreenEdits.Reset(Session.Project, page, box));
        }
    }

    [CommunityToolkit.Mvvm.Input.RelayCommand]
    private void ResetAllBoxes()
    {
        Session.Change("tech-box-reset-all", () => TechScreenEdits.ResetAll(Session.Project));
        Refresh();
    }

    // Cada retoque es un paso de deshacer; después se vuelve a repartir y el recuadro sigue elegido.
    private void EditBox(string key, Action action)
    {
        Session.Change(key, action);
        Refresh();
    }

    private void SelectBox(TechScreenBox? box)
    {
        _selecting = true;
        try
        {
            SelectedBox = box;
            SplitAsset = SplitOptions.FirstOrDefault();
            OnPropertyChanged(nameof(HasSelectedBox));
            OnPropertyChanged(nameof(SelectedBoxTitle));
            OnPropertyChanged(nameof(BoxScreenIndex));
            OnPropertyChanged(nameof(BoxLeft));
            OnPropertyChanged(nameof(BoxTop));
            OnPropertyChanged(nameof(BoxRows));
            OnPropertyChanged(nameof(BoxRowsHint));
            OnPropertyChanged(nameof(BoxScale));
            OnPropertyChanged(nameof(SplitOptions));
            OnPropertyChanged(nameof(CanSplit));
        }
        finally
        {
            _selecting = false;
        }
    }

    partial void OnSelectedPageChanged(TechPageOption? value)
    {
        // Al cambiar de pantalla a mano, el recuadro elegido deja de estar a la vista.
        if (_selectedBox is { } key && value?.Page.Boxes.FirstOrDefault(b => value.Page.Reference == key.Reference && b.Key == key.Key && b.Part == key.Part) is { } box)
        {
            SelectBox(box);
        }
        else
        {
            _selectedBox = null;
            SelectBox(null);
        }
    }

    // Vuelve a repartir y a dibujar, quedándose en la misma pantalla si sigue existiendo, o en la del recuadro
    // elegido si se ha movido a otra.
    public void Refresh()
    {
        var project = Session.Project;
        var plan = TechScreens.Plan(project);
        var selected = SelectedPage?.Page.Number;
        var boxKey = _selectedBox;
        Pages.Clear();
        foreach (var page in plan.Pages)
        {
            Pages.Add(new TechPageOption(page, Core.Screen.Name(project.ScreenPrefix, page.Number), project.Screens[page.Number - 1].Description));
        }
        _selectedBox = boxKey;
        var withBox = boxKey is { } k
            ? Pages.FirstOrDefault(p => p.Page.Reference == k.Reference && p.Page.Boxes.Any(b => b.Key == k.Key && b.Part == k.Part))
            : null;
        SelectedPage = withBox ?? Pages.FirstOrDefault(p => p.Page.Number == selected) ?? Pages.FirstOrDefault();
        HasPages = Pages.Count > 0;
        UpdateSlots(plan);
        Warnings.Clear();
        foreach (var warning in plan.Warnings)
        {
            Warnings.Add(warning);
        }
        Errors.Clear();
        foreach (var error in plan.Errors)
        {
            Errors.Add(error);
        }
        HasWarnings = Warnings.Count > 0;
        HasErrors = Errors.Count > 0;
    }

    // Las filas se actualizan en su sitio si siguen siendo los mismos recuadros (al cambiar una pantalla, el
    // desplegable que se está usando no se rehace); si cambian (partir, otras features), se rehacen.
    private void UpdateSlots(TechScreenPlan plan)
    {
        if (Slots.Count == plan.Slots.Count && Slots.Zip(plan.Slots).All(x => x.First.Is(x.Second)))
        {
            foreach (var (row, slot) in Slots.Zip(plan.Slots))
            {
                row.Update(slot);
            }
            return;
        }
        Slots.Clear();
        foreach (var slot in plan.Slots)
        {
            Slots.Add(new TechSlotRowViewModel(Session, slot, Refresh));
        }
    }
}

// Un recuadro (o una parte «(cont.)») y su pantalla: «—» no sale (en una parte, va con la primera) o 01…24.
public sealed class TechSlotRowViewModel(Session session, TechBoxSlot slot, Action changed) : EditableViewModel(session)
{
    private TechBoxSlot _slot = slot;

    public static IReadOnlyList<string> ScreenOptions(string none) =>
        [none, .. Enumerable.Range(1, Core.Screen.Count).Select(n => n.ToString("00", CultureInfo.InvariantCulture))];

    public string Reference => _slot.Reference == 0 ? L.T("Reservas") : $"Ref{_slot.Reference}";
    public string Title => _slot.Title;
    public int Features => _slot.Features;
    public bool IsPart => _slot.Part > 0;
    public bool IsHidden => _slot.ShownIn is null;

    public IReadOnlyList<string> Options { get; } = ScreenOptions(slot.Part > 0 ? L.T("Con la 1.ª parte") : L.T("—"));

    public int SelectedIndex
    {
        get => _slot.Page ?? 0;
        set
        {
            if (value < 0 || value == SelectedIndex)
            {
                return;
            }
            Session.Change("tech-slot-page", () => TechScreenEdits.Assign(Session.Project, _slot, value == 0 ? null : value));
            changed();
        }
    }

    public bool Is(TechBoxSlot other) => other.Reference == _slot.Reference && other.Key == _slot.Key && other.Part == _slot.Part;

    public void Update(TechBoxSlot slot)
    {
        _slot = slot;
        OnPropertyChanged(nameof(Title));
        OnPropertyChanged(nameof(Features));
        OnPropertyChanged(nameof(IsHidden));
        OnPropertyChanged(nameof(SelectedIndex));
    }
}

public sealed class ShortNameRowViewModel(Session session, string kind, string name, Action changed) : EditableViewModel(session)
{
    public string Kind { get; } = kind;
    public string Name { get; } = name;

    public string ShortName
    {
        get => Session.Project.TechScreens.ShortNames.TryGetValue(Name, out var s) ? s : "";
        set
        {
            if (Edit(ShortName, value.Trim(), Set))
            {
                changed();
            }
        }
    }

    private void Set(string value)
    {
        if (value.Length > 0)
        {
            Session.Project.TechScreens.ShortNames[Name] = value;
        }
        else
        {
            Session.Project.TechScreens.ShortNames.Remove(Name);
        }
    }
}

// Un color del estilo de las pantallas, para el selector de color.
public sealed class StyleColorViewModel(Session session, string label, Func<TechScreenStyle, string> get, Action<TechScreenStyle, string> set, Action changed)
    : EditableViewModel(session)
{
    public string Label { get; } = label;

    public Avalonia.Media.Color Color
    {
        get
        {
            var (r, g, b) = TechScreenColors.Parse(get(Session.Project.TechScreens.Style));
            return Avalonia.Media.Color.FromRgb(r, g, b);
        }
        set
        {
            if (Edit(get(Session.Project.TechScreens.Style), TechScreenColors.Format(value.R, value.G, value.B), v => set(Session.Project.TechScreens.Style, v)))
            {
                changed();
            }
        }
    }

    public void Refresh() => OnPropertyChanged(nameof(Color));
}

public sealed record TechPageOption(TechScreenPage Page, string Name, string Description)
{
    public string Text => Description.Length > 0 ? $"{Name} · {Description}" : $"{Name} · {Page.DefaultDescription}";
}
