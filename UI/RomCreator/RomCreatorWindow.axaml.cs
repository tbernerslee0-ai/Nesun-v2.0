using Avalonia.Controls;
using Avalonia.Interactivity;
using Mesen.Debugger.Utilities;

namespace Nesun.RomCreator
{
    public partial class RomCreatorWindow : Window
    {
        public RomCreatorWindow()
        {
            InitializeComponent();
        }

        private void OnOpenTileEditorClick(object? sender, RoutedEventArgs e)
        {
            DebugWindowManager.OpenDebugWindow(DebugWindow.TileEditor);
        }

        private void OnBuildAndRunClick(object? sender, RoutedEventArgs e)
        {
            string target = (TargetComboBox.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "NES_NTSC";
            int mapper = int.Parse((MapperComboBox.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "0");

            // Next: pass target, mapper, and block tree into RomBuilderService
        }
    }
}
