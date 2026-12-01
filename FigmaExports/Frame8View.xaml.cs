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
        active.SetResourceReference(BackgroundProperty, "Tint");
        active.FontWeight = System.Windows.FontWeights.SemiBold;
        System.Windows.Automation.AutomationProperties.SetItemStatus(active, "Current page");
    }
}
