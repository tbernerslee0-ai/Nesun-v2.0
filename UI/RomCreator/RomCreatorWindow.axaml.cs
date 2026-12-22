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

		  private readonly RomBuilderService _builder = new RomBuilderService();
        private readonly BlockTranspiler _transpiler = new BlockTranspiler();
		 
        private void OnBuildAndRunClick(object? sender, RoutedEventArgs e)
        {
            string target = (TargetComboBox.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "NES_NTSC";
            int mapper = int.Parse((MapperComboBox.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "0");

            // Example block tree
			  var blocks = new List<ScratchBlock>
			  {
				  new ScratchBlock { Type = BlockType.SetSpriteTile, SpriteIndex = 0, Value1 = 0x01, Value2 = 0 },
				  new ScratchBlock
				  {
					  Type = BlockType.WhenButtonPressed,
					  Button = NesButton.Right,
					  Children = { new ScratchBlock { Type = BlockType.MoveX, SpriteIndex = 0, Value1 = 2 } }
				  },
				  new ScratchBlock
				  {
					  Type = BlockType.WhenButtonPressed,
					  Button = NesButton.Left,
					  Children = { new ScratchBlock { Type = BlockType.MoveX, SpriteIndex = 0, Value1 = -2 } }
				  }
				  new ScratchBlock
				  {
					  Type = BlockType.WhenButtonPressed,
					  Button = NesButton.A,
					  Children = { new ScratchBlock { Type = BlockType.SwitchChrBank, Value1 = 2 } }
				  }
			  };

			  string generatedAsm = _transpiler.Transpile(blocks, mapper);
			  _builder.BuildAndBootRom(target, mapper, generatedAsm);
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
