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
		 private readonly RomBuilderService _builder = new RomBuilderService();

		 private void OnBuildAndRunClick(object? sender, RoutedEventArgs e)
		 {
			 string target = (TargetComboBox.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "NES_NTSC";
			 int mapper = int.Parse((MapperComboBox.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "0");

			 // Example Scratch block output: moves Sprite 0 right by 1 pixel every frame
			 string sampleBlockAsm = @"
			     LDA #$80
				  STA $0200   ; Sprite 0 Y
				  LDA #$00
				  STA $0201   ; Sprite 0 Tile ID
				  STA $0202   ; Sprite 0 Attributes
				  INC $0203   ; Sprite 0 X++
				";

		      _builder.BuildAndBootRom(target, mapper, sampleBlockAsm);
		 }
    }
}
