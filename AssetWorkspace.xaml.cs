using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;

namespace TrackDeck;

public partial class AssetWorkspace : UserControl
{
    private readonly AssetStore _store;

    internal AssetWorkspace(AssetStore store, string page)
    {
        _store = store;
        InitializeComponent();
        Heading.Text = page;
        RegisterPanel.Visibility = page == "Assets" ? Visibility.Visible : Visibility.Collapsed;
        AssignmentPanel.Visibility = page == "Assignment" ? Visibility.Visible : Visibility.Collapsed;
        RepairPanel.Visibility = page == "Maintenance" ? Visibility.Visible : Visibility.Collapsed;
        RefreshSelected();
        Try(() => Refresh(), "");
    }

    private Asset? Selected => AssetList.SelectedItem as Asset;

    private void Refresh(string? tag = null)
    {
        tag ??= Selected?.Tag;
        string search = Search.Text.Trim();
        var rows = _store.Assets.Where(a => Matches(a.Tag) || Matches(a.Name) || Matches(a.Category)
            || Matches(a.Location) || Matches(a.AssignedTo) || Matches(a.Status)).ToArray();
        AssetList.ItemsSource = rows;
        AssetList.SelectedItem = rows.FirstOrDefault(a => a.Tag == tag);

        bool Matches(string value) => value.Contains(search, StringComparison.OrdinalIgnoreCase);
    }

    private void RefreshSelected()
    {
        var asset = Selected;
        bool repairing = asset?.RepairNote.Length > 0;
        SelectedDetails.Text = asset is null ? "Select an asset in the list." :
            asset.Tag + " · " + asset.Name + "\n" + asset.Status
            + (repairing ? "\n" + asset.RepairNote : "");
        MoveInput.Text = asset?.Location ?? "";
        AssigneeInput.Text = asset?.AssignedTo ?? "";
        RepairInput.Text = asset?.RepairNote ?? "";
        MoveButton.IsEnabled = asset is not null;
        AssignButton.IsEnabled = asset is not null && !repairing;
        ReturnButton.IsEnabled = asset?.AssignedTo.Length > 0;
        StartButton.IsEnabled = asset is not null && !repairing;
        CloseButton.IsEnabled = repairing;
    }

    private void SearchChanged(object sender, TextChangedEventArgs e)
    {
        if (AssetList is not null) Try(() => Refresh(), "");
    }

    private void SelectionChanged(object sender, SelectionChangedEventArgs e) => RefreshSelected();

    private void AddAsset(object sender, RoutedEventArgs e) => Try(() =>
    {
        var tag = TagInput.Text.Trim().ToUpperInvariant();
        _store.Add(tag, NameInput.Text, CategoryInput.Text, LocationInput.Text);
        TagInput.Clear();
        NameInput.Clear();
        CategoryInput.Clear();
        LocationInput.Clear();
        Search.Clear();
        Refresh(tag);
    }, "Asset saved.");

    private void MoveAsset(object sender, RoutedEventArgs e) =>
        Update(tag => _store.Move(tag, MoveInput.Text), "Location updated.");
    private void AssignAsset(object sender, RoutedEventArgs e) =>
        Update(tag => _store.Assign(tag, AssigneeInput.Text), "Asset assigned.");
    private void ReturnAsset(object sender, RoutedEventArgs e) =>
        Update(_store.Return, "Asset returned.");
    private void StartRepair(object sender, RoutedEventArgs e) =>
        Update(tag => _store.StartRepair(tag, RepairInput.Text), "Repair opened.");
    private void CloseRepair(object sender, RoutedEventArgs e) =>
        Update(_store.CloseRepair, "Repair closed.");

    private void Update(Action<string> action, string message)
    {
        if (Selected is not Asset asset) return;
        Try(() => { action(asset.Tag); Refresh(asset.Tag); }, message);
    }

    private void Try(Action action, string message)
    {
        try { action(); Feedback.Text = message; }
        catch (InvalidOperationException error) { Feedback.Text = error.Message; }
        catch (JsonException) { Feedback.Text = "The saved asset file is invalid. Restore a valid copy to continue."; }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        { Feedback.Text = "TrackDeck could not access the asset file. Try again after checking the file."; }
    }
}
