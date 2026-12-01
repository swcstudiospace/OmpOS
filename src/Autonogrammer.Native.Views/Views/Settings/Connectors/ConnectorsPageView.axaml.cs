using Autonogrammer.Presentation.Settings.Connectors;
using Avalonia.Controls;
using Avalonia.Interactivity;

namespace Autonogrammer.Native.Views.Settings;

/// <summary>
/// The Connectors page: one card per server, a connection chip, a Check connection button and a three-state control per tool.
/// The button is the only check. The settings window draws it with the page's cards and check source.
/// </summary>
public partial class ConnectorsPageView : UserControl
{
    private ConnectorMatrixModel? _matrix;
    private IConnectorCheckSource? _checks;
    private readonly UiAsyncGuard _guard = new();

    /// <summary>Creates a view with no cards.</summary>
    public ConnectorsPageView()
    {
        InitializeComponent();
    }

    /// <summary>Gets the notice that Auto does not trust readOnlyHint.</summary>
    internal TextBlock NoticeText => Notice;

    /// <summary>Binds cards. A check runs only when the user presses Check connection.</summary>
    /// <param name="matrix">The permission matrix.</param>
    /// <param name="cards">The cards to show.</param>
    /// <param name="checks">The explicit check, or null when the button should do nothing.</param>
    public void Show(ConnectorMatrixModel matrix, IReadOnlyList<ConnectorCardModel> cards, IConnectorCheckSource? checks)
    {
        ArgumentNullException.ThrowIfNull(matrix);
        ArgumentNullException.ThrowIfNull(cards);
        _matrix = matrix;
        _checks = checks;
        Cards.ItemsSource = cards;
    }

    private void OnCheckClick(object? sender, RoutedEventArgs e)
    {
        if (_checks is { } checks && _matrix is { } matrix && sender is Button { Tag: string serverId })
        {
            _guard.Run(() => ApplyCheckAsync(checks, matrix, serverId), "ConnectorsPageView.Check");
        }
    }

    private async Task ApplyCheckAsync(IConnectorCheckSource checks, ConnectorMatrixModel matrix, string serverId)
    {
        var snapshot = await checks.CheckAsync(serverId, CancellationToken.None).ConfigureAwait(true);
        if (Cards.ItemsSource is IEnumerable<ConnectorCardModel> cards)
        {
            var card = cards.FirstOrDefault(item => string.Equals(item.ServerId, serverId, StringComparison.Ordinal));
            card?.ApplyCheck(snapshot.State, matrix.Rows(serverId, snapshot.ToolNames), matrix.ServerState(serverId));
        }
    }

    // A server-level change writes the server policy, then redraws the card's tool rows, since the server policy sets each tool's effective
    // state. A selection the matrix already holds writes nothing, so the initial binding leaves the permissions file as it is.
    private void OnServerStateChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_matrix is null || sender is not ComboBox { Tag: string serverId, SelectedItem: string label })
        {
            return;
        }

        var state = ConnectorStateLabels.Parse(label);
        if (_matrix.ServerState(serverId) == state)
        {
            return;
        }

        _matrix.SetServerState(serverId, state);
        RedrawTools(serverId);
    }

    // A tool selection the matrix already shows writes nothing, so the initial binding leaves the permissions file as it is.
    private void OnToolStateChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_matrix is null || sender is not ComboBox { DataContext: ConnectorToolRow row, SelectedItem: string label })
        {
            return;
        }

        var state = ConnectorStateLabels.Parse(label);
        if (_matrix.ToolState(row.ServerId, row.Name) != state)
        {
            _matrix.SetToolState(row.ServerId, row.Name, state);
        }
    }

    // Rebuilds a card's rows from the tool names it already lists, under the matrix's current policy. No check runs.
    private void RedrawTools(string serverId)
    {
        if (_matrix is null || Cards.ItemsSource is not IEnumerable<ConnectorCardModel> cards)
        {
            return;
        }

        var card = cards.FirstOrDefault(item => string.Equals(item.ServerId, serverId, StringComparison.Ordinal));
        if (card is null)
        {
            return;
        }

        var names = card.Tools.Select(tool => tool.Name).ToList();
        card.ApplyCheck(card.ConnectionState, _matrix.Rows(serverId, names), _matrix.ServerState(serverId));
    }
}
