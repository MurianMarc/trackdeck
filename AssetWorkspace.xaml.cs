using System.Collections.ObjectModel;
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
    private string _category = "";
    private readonly ObservableCollection<ExtraField> _extraFields = [];
    private sealed class ExtraField
    {
        public string Name { get; set; } = "";
        public string Value { get; set; } = "";
    }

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
        CategoryFilters.Visibility = page == "Assets" ? Visibility.Visible : Visibility.Hidden;
        SelectionCard.Visibility = page == "Assets" ? Visibility.Collapsed : Visibility.Visible;
        if (page == "Assignment")
        {
            LeftColumn.Width = new GridLength(485);
            RightColumn.Width = new GridLength(1, GridUnitType.Star);
            Grid.SetColumn(EditorPanel, 0);
            Grid.SetColumn(TablePanel, 1);
            TablePanel.Margin = new Thickness(20, 0, 0, 0);
        }
        ShowCategorySelection();
        ExtraFields.ItemsSource = _extraFields;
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
                || Matches(a.Location) || Matches(a.AssignedTo) || Matches(a.Status)
                || a.Labels?.Any(label => Matches(label.Key) || Matches(label.Value)) == true)).ToArray();
        AssetList.ItemsSource = rows;
        AssetList.SelectedItem = rows.FirstOrDefault(a => a.Tag == tag);

        bool Matches(string value) => value.Contains(search, StringComparison.OrdinalIgnoreCase);
    }

    private void RefreshSelected()
    {
        var asset = Selected;
        bool repairing = asset?.RepairNote.Length > 0;
        var labels = asset?.Labels;
        bool hasLabels = labels is { Count: > 0 };
        SelectionCard.Visibility = _page != "Assets" || hasLabels ? Visibility.Visible : Visibility.Collapsed;
        AssignmentAlert.Visibility = repairing && _page == "Assignment" ? Visibility.Visible : Visibility.Collapsed;
        SelectedDetails.Text = asset is null ? "Select an asset in the list." :
            asset.Tag + " · " + asset.Name + "\n" + asset.Status
            + (repairing ? "\n" + asset.RepairNote : "")
            + (hasLabels ? "\n" + string.Join("\n", labels!.Select(field => field.Key + " · " + field.Value)) : "");
        MoveInput.Text = asset?.Location ?? "";
        AssigneeInput.Text = asset?.AssignedTo ?? "";
        RepairInput.Clear();
        RepairNoteLabel.Content = repairing ? "Closing note (optional)" : "Repair note";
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

    private void RefreshChoices()
    {
        var assets = _assets;
        string[] defaults = ["Computer", "Projector", "Peripheral", "Network equipment"];
        CategoryInput.ItemsSource = defaults.Concat(assets.Select(asset => asset.Category))
            .Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(type => type).ToArray();
        ExtraFields.Tag = assets.SelectMany(asset => asset.Labels?.Keys.AsEnumerable() ?? [])
            .Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(label => label).ToArray();
    }

    private void Reload(string? tag = null)
    {
        _assets = _store.Assets;
        if (_page == "Assets") RefreshChoices();
        Refresh(tag);
    }

    private void OpenTypeSuggestions(object sender, TextCompositionEventArgs e) => CategoryInput.IsDropDownOpen = true;

    private void ExpandExtraFields(object sender, RoutedEventArgs e)
    {
        if (_extraFields.Count == 0) _extraFields.Add(new ExtraField());
    }

    private void AddExtraField(object sender, RoutedEventArgs e) => _extraFields.Add(new ExtraField());

    private void RemoveExtraField(object sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: ExtraField field }) _extraFields.Remove(field);
        if (_extraFields.Count == 0) CustomLabels.IsExpanded = false;
    }

    private Dictionary<string, string> CollectExtraFields()
    {
        string[] builtIn = ["Tag", "Asset tag", "Name", "Asset name", "Category", "Type", "Asset type",
            "Location", "Status", "Assignee", "Assigned to", "Repair note"];
        var fields = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var field in _extraFields)
        {
            string name = field.Name.Trim();
            string value = field.Value.Trim();
            if (name.Length == 0 && value.Length == 0) continue;
            if (name.Length is 0 or > 40 || value.Length == 0)
                throw new InvalidOperationException("Each extra field needs a name of up to 40 characters and a value.");
            if (builtIn.Contains(name, StringComparer.OrdinalIgnoreCase))
                throw new InvalidOperationException(name + " is already a standard field.");
            if (!fields.TryAdd(name, value))
                throw new InvalidOperationException("Enter " + name + " only once.");
        }
        return fields;
    }

    private void FilterCategory(object sender, RoutedEventArgs e)
    {
        _category = ((Button)sender).Tag as string ?? "";
        ShowCategorySelection();
        Try(() => Refresh(), "");
    }

    private void ShowCategorySelection()
    {
        foreach (var button in CategoryFilters.Children.OfType<Button>())
        {
            bool selected = Equals(button.Tag, _category);
            button.Background = (System.Windows.Media.Brush)FindResource(selected ? "Gold" : "Ink");
            button.Foreground = (System.Windows.Media.Brush)FindResource(selected ? "Ink" : "Gold");
        }
    }

    private void AddAsset(object sender, RoutedEventArgs e) => Try(() =>
    {
        var tag = TagInput.Text.Trim().ToUpperInvariant();
        _store.Add(tag, NameInput.Text, CategoryInput.Text, LocationInput.Text, CollectExtraFields());
        TagInput.Clear();
        NameInput.Clear();
        CategoryInput.SelectedIndex = -1;
        CategoryInput.Text = "";
        LocationInput.Clear();
        _extraFields.Clear();
        CustomLabels.IsExpanded = false;
        _category = "";
        ShowCategorySelection();
        Search.Clear();
        Reload(tag);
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
