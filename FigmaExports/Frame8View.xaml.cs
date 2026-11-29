using System.Windows.Controls;

namespace FigmaExports;

public partial class Frame8View : UserControl
{
    public Frame8View()
    {
        InitializeComponent();
    }

    internal void Highlight(Button active)
    {
        DashboardFill.Opacity = DashboardIcon.Opacity = active == DashboardButton ? 1 : 0.36;
        AssetsFill.Opacity = AssetsIcon.Opacity = active == AssetsButton ? 1 : 0.36;
        AssignmentsFill.Opacity = AssignmentsIcon.Opacity = active == AssignmentsButton ? 1 : 0.36;
        MaintenanceFill.Opacity = MaintenanceIcon.Opacity = active == MaintenanceButton ? 1 : 0.36;
        UsersFill.Opacity = UsersIcon.Opacity = active == UsersButton ? 1 : 0.36;
    }
}
