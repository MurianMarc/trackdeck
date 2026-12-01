using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Data.Sqlite;

namespace TrackDeck;

public partial class AssetWorkspace : UserControl
{
    private readonly AssetStore _store;
    private IReadOnlyList<Asset> _assets = [];
    private readonly string _page;
    private const string AllTypes = "All types";
    private string _category = "";
    private bool _updatingFilters;
    internal AssetWorkspace(AssetStore store, string page)
    {
        _store = store;
        _page = page;
        InitializeComponent();
        Heading.Text = page;
        EditorTitle.Text = page switch
        {
            "Assets" => "Add Asset",
            "Assignment" => "Assign / Transfer Asset",
            _ => "Maintenance Record"
        };
        RegisterPanel.Visibility = page == "Assets" ? Visibility.Visible : Visibility.Collapsed;
        SaveAssetButton.Visibility = RegisterPanel.Visibility;
        AssignmentPanel.Visibility = page == "Assignment" ? Visibility.Visible : Visibility.Collapsed;
        RepairPanel.Visibility = page == "Maintenance" ? Visibility.Visible : Visibility.Collapsed;
        bool isRegister = page == "Assets";
        CloseEditorButton.Visibility = isRegister ? Visibility.Visible : Visibility.Collapsed;
        AddAssetButton.Visibility = isRegister ? Visibility.Visible : Visibility.Collapsed;
        SetEditorOpen(!isRegister);
        SizeChanged += (_, _) => ArrangeEditor();
        RefreshSelected();
        Try(() => Reload(), "");
    }

    private Asset? Selected => AssetList.SelectedItem as Asset;

    private void Refresh(string? tag = null)
    {
        tag ??= Selected?.Tag;
        string search = Search.Text.Trim();
        var rows = _assets.Where(a =>
            (_category.Length == 0 || string.Equals(a.Category, _category, StringComparison.OrdinalIgnoreCase))
            && (Matches(a.Tag) || Matches(a.Name) || Matches(a.Category)
                || Matches(a.Location) || Matches(a.AssignedTo) || Matches(a.Status))).ToArray();
        AssetList.ItemsSource = rows;
        AssetList.SelectedItem = rows.FirstOrDefault(a => a.Tag == tag);
        EmptyResults.Visibility = rows.Length == 0 ? Visibility.Visible : Visibility.Collapsed;

        bool Matches(string value) => value.Contains(search, StringComparison.OrdinalIgnoreCase);
    }

    private void RefreshSelected()
    {
        var asset = Selected;
        bool repairing = asset?.RepairNote.Length > 0;
        SelectionCard.Visibility = _page != "Assets" ? Visibility.Visible : Visibility.Collapsed;
        AssignmentAlert.Visibility = repairing && _page == "Assignment" ? Visibility.Visible : Visibility.Collapsed;
        SelectedDetails.Text = asset is null ? "Select an asset in the list." :
            asset.Tag + " · " + asset.Name + "\n" + asset.Status + " · " + asset.Location
            + (asset.AssignedTo.Length > 0 ? "\nAssigned to " + asset.AssignedTo : "")
            + (repairing ? "\n" + asset.RepairNote : "");
        MoveInput.Text = asset?.Location ?? "";
        AssigneeInput.Text = asset?.AssignedTo ?? "";
        RepairInput.Clear();
        RepairNoteLabel.Content = repairing ? "Closing note (optional)" : "Repair note";
        MoveButton.IsEnabled = asset is not null;
        AssignButton.IsEnabled = asset is not null && !repairing;
        ReturnButton.IsEnabled = asset?.AssignedTo.Length > 0;
        StartButton.IsEnabled = asset is not null && !repairing;
        CloseButton.IsEnabled = repairing;
        StartButton.Visibility = repairing ? Visibility.Collapsed : Visibility.Visible;
        CloseButton.Visibility = repairing ? Visibility.Visible : Visibility.Collapsed;
    }

    private void SearchChanged(object sender, TextChangedEventArgs e)
    {
        if (AssetList is not null) Try(() => Refresh(), "");
    }

    private void SelectionChanged(object sender, SelectionChangedEventArgs e) => RefreshSelected();

    private void RefreshChoices()
    {
        var assets = _assets;
        string[] defaults = ["Computer", "Projector", "Peripheral", "Network equipment"];
        var types = Choices(defaults.Concat(assets.Select(asset => asset.Category)));
        var locations = Choices(assets.Select(asset => asset.Location));
        var selectedType = CategoryInput.SelectedItem as string;
        CategoryInput.ItemsSource = types;
        CategoryInput.SelectedItem = types.FirstOrDefault(type =>
            string.Equals(type, selectedType, StringComparison.OrdinalIgnoreCase));
        SetSuggestions(LocationInput, locations);
        SetSuggestions(MoveInput, locations);
        SetSuggestions(AssigneeInput, Choices(assets.Select(asset => asset.AssignedTo)));
        _updatingFilters = true;
        CategoryFilters.ItemsSource = new[] { AllTypes }.Concat(types);
        CategoryFilters.SelectedIndex = Array.FindIndex(types,
            value => string.Equals(value, _category, StringComparison.OrdinalIgnoreCase)) + 1;
        _updatingFilters = false;
    }

    private static string[] Choices(IEnumerable<string> source) => source
        .Where(value => !string.IsNullOrWhiteSpace(value))
        .Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(value => value, StringComparer.CurrentCultureIgnoreCase).ToArray();

    private static void SetSuggestions(ComboBox box, string[] choices)
    {
        string draft = box.Text;
        box.ItemsSource = choices;
        box.Text = draft;
    }

    private void Reload(string? tag = null)
    {
        _assets = _store.Assets;
        RefreshChoices();
        Refresh(tag);
    }

    private void OpenTypeSuggestions(object sender, TextCompositionEventArgs e)
    {
        if (sender is ComboBox box && box.HasItems) box.IsDropDownOpen = true;
    }

    private void FilterCategory(object sender, SelectionChangedEventArgs e)
    {
        if (_updatingFilters || AssetList is null) return;
        _category = CategoryFilters.SelectedIndex > 0 ? (string)CategoryFilters.SelectedItem : "";
        Try(() => Refresh(), "");
    }

    private void OpenEditor(object sender, RoutedEventArgs e)
    {
        SetEditorOpen(true);
        TagInput.Focus();
    }

    private void CloseEditor(object sender, RoutedEventArgs e)
    {
        SetEditorOpen(false);
        AddAssetButton.Focus();
    }

    private void SetEditorOpen(bool open)
    {
        EditorPanel.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
        AddAssetButton.IsEnabled = !open;
        ArrangeEditor();
    }

    private void ArrangeEditor()
    {
        bool open = EditorPanel.Visibility == Visibility.Visible;
        bool fullWidth = open && _page == "Assets" && ActualWidth > 0 && ActualWidth < 960;
        EditorColumn.Width = new GridLength(open && !fullWidth ? 320 : 0);
        Grid.SetColumn(EditorPanel, fullWidth ? 0 : 1);
        EditorPanel.Margin = fullWidth ? new Thickness(0) : new Thickness(12, 0, 0, 0);
        TablePanel.Visibility = fullWidth ? Visibility.Collapsed : Visibility.Visible;
    }

    private void AddAsset(object sender, RoutedEventArgs e) => Try(() =>
    {
        var tag = TagInput.Text.Trim().ToUpperInvariant();
        if (CategoryInput.SelectedItem is not string type)
            throw new InvalidOperationException("Select an asset type.");
        _store.Add(tag, NameInput.Text, type, LocationInput.Text);
        TagInput.Clear();
        NameInput.Clear();
        CategoryInput.SelectedIndex = -1;
        LocationInput.SelectedIndex = -1;
        LocationInput.Text = "";
        _category = "";
        Search.Clear();
        Reload(tag);
        SetEditorOpen(false);
        AssetList.ScrollIntoView(AssetList.SelectedItem);
        AssetList.Focus();
    }, "Asset saved.");

    private void MoveAsset(object sender, RoutedEventArgs e) =>
        Update(asset => _store.Move(asset.Tag, MoveInput.Text), "Location updated.", preserveAssignee: true);
    private void AssignAsset(object sender, RoutedEventArgs e) =>
        Update(asset => _store.Assign(asset, AssigneeInput.Text), "Asset assigned.", preserveLocation: true);
    private void ReturnAsset(object sender, RoutedEventArgs e) =>
        Update(_store.Return, "Asset returned.", preserveLocation: true);
    private void StartRepair(object sender, RoutedEventArgs e) =>
        Update(asset => _store.StartRepair(asset.Tag, RepairInput.Text), "Repair opened.");
    private void CloseRepair(object sender, RoutedEventArgs e) =>
        Update(asset => _store.CloseRepair(asset, RepairInput.Text), "Repair closed.");

    private void Update(Func<Asset, bool> action, string message, bool preserveLocation = false, bool preserveAssignee = false)
    {
        if (Selected is not Asset asset) return;
        string? locationDraft = preserveLocation && MoveInput.Text != asset.Location ? MoveInput.Text : null;
        string? assigneeDraft = preserveAssignee && AssigneeInput.Text != asset.AssignedTo ? AssigneeInput.Text : null;
        Try(() =>
        {
            string feedback;
            try
            {
                feedback = action(asset) ? message : "No changes to save.";
            }
            catch (StaleAssetException error)
            {
                feedback = error.Message;
            }
            Reload(asset.Tag);
            if (Selected?.Tag == asset.Tag)
            {
                if (locationDraft is not null) MoveInput.Text = locationDraft;
                if (assigneeDraft is not null) AssigneeInput.Text = assigneeDraft;
            }
            Feedback.Text = feedback;
        }, null);
    }

    private void Try(Action action, string? message)
    {
        try
        {
            action();
            if (message is not null) Feedback.Text = message;
        }
        catch (InvalidOperationException error) { Feedback.Text = error.Message; }
        catch (JsonException) { Feedback.Text = "The saved asset file is invalid. Restore a valid copy to continue."; }
        catch (SqliteException) { Feedback.Text = "TrackDeck could not save or read the local database. Try again."; }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        { Feedback.Text = "TrackDeck could not access the asset file. Try again after checking the file."; }
    }
}
