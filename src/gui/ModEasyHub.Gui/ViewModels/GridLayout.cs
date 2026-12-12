namespace ModEasyHub.Gui.ViewModels;

/// <summary>
/// Cómo se reparte la cuadrícula de juegos según el ancho de la ventana (ver "Extra step" del plan de la v2):
/// 5 columnas a 800 px y una más cada 360 px, hasta 8; las tarjetas llenan el ancho y crecen;
/// la cabecera nunca es más pequeña que a 800 px.
/// </summary>
/// <param name="Columns">Tarjetas por fila.</param>
/// <param name="UiScale">Escala de la cabecera y de los márgenes: 1 a 800 px, 1,4 a 1920 px o más.</param>
/// <param name="CardScale">Escala del contenido de cada tarjeta: su ancho entre 140 px (nunca menos de 0,9).</param>
public sealed record GridLayout(int Columns, double UiScale, double CardScale)
{
    public const double DefaultWindowWidth = 800;
    private const double FullScreenWidth = 1920;
    private const double MaxUiScale = 1.4;
    private const int DefaultColumns = 5;
    private const int MaxColumns = 8;
    private const double WidthPerExtraColumn = 360;
    private const double Margin = 24;

    /// <summary>
    /// Holgura entre la cuadrícula y el borde de la zona con scroll, a cada lado. Sin ella, el borde derecho de la
    /// última columna cae justo en el límite que recorta el ScrollViewer y se ve cortado. Debe coincidir con el
    /// Margin del ItemsControl en MainWindow.axaml.
    /// </summary>
    public const double Inset = 2;
    private const double Gap = 12;
    private const double MinCardWidth = 128;
    private const double BaseCardWidth = 140;
    private const double MinCardScale = 0.9;

    public static GridLayout Default { get; } = For(DefaultWindowWidth);

    public static GridLayout For(double windowWidth)
    {
        var t = Math.Clamp((windowWidth - DefaultWindowWidth) / (FullScreenWidth - DefaultWindowWidth), 0, 1);
        var ui = 1 + (MaxUiScale - 1) * t;
        var gap = Gap * ui;
        var inner = Math.Max(0, windowWidth - 2 * Margin * ui - 2 * Inset);

        var columns = windowWidth >= DefaultWindowWidth
            ? Math.Min(MaxColumns, DefaultColumns + (int)Math.Floor((windowWidth - DefaultWindowWidth) / WidthPerExtraColumn))
            : Math.Clamp((int)Math.Floor((inner + gap) / (MinCardWidth + gap)), 1, DefaultColumns);

        var cardWidth = (inner - gap * (columns - 1)) / columns;
        return new GridLayout(columns, ui, Math.Max(MinCardScale, cardWidth / BaseCardWidth));
    }
}
