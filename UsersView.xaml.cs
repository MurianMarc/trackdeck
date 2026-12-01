using System.Windows.Controls;

namespace TrackDeck;

public partial class UsersView : UserControl
{
    internal UsersView(AssetStore store)
    {
        InitializeComponent();
        Account.Text = "Local account · " + (store.ActorUsername ?? store.ReadAccount()?.Username);
        var assignees = store.ActiveAssignees();
        Assignees.ItemsSource = assignees.Length == 0 ? ["No active assignments."] : assignees;
    }
}
