using System;
using System.Collections.ObjectModel;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Mesen.Debugger.Utilities;

namespace Nesun.RomCreator
{
    public partial class RomCreatorWindow : Window
	 public BlockType SelectedChildType { get; set; } = BlockType.MoveX;
    {
        private readonly RomBuilderService _builder = new RomBuilderService();
        private readonly BlockTranspiler _transpiler = new BlockTranspiler();

        public ObservableCollection<ScratchBlock> RootBlocks { get; } = new ObservableCollection<ScratchBlock>();

        public RomCreatorWindow()
        {
            InitializeComponent();
            DataContext = this;

            // Pre-populate a starter script so users can click Build & Run immediately
            RootBlocks.Add(new ScratchBlock { Type = BlockType.SetSpriteTile, SpriteIndex = 0, Value1 = 1, Value2 = 0 });
            RootBlocks.Add(new ScratchBlock
            {
                Type = BlockType.WhenButtonPressed,
                Button = NesButton.Right,
                Children = { new ScratchBlock { Type = BlockType.MoveX, SpriteIndex = 0, Value1 = 2 } }
            });
        }

        private void OnAddPaletteBlockClick(object? sender, RoutedEventArgs e)
        {
            if (sender is Button btn && Enum.TryParse<BlockType>(btn.Tag?.ToString(), out var blockType))
            {
                RootBlocks.Add(CreateDefaultBlock(blockType));
            }
        }

        private void OnAddChildBlockClick(object? sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is ScratchBlock parentBlock)
            {
                // Adds a MoveX action inside the C-block (user can also add others via code/context)
                parentBlock.Children.Add(CreateDefaultBlock(parentBlock.SelectedChildType));
            }
        }

        private void OnMoveBlockUpClick(object? sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is ScratchBlock target)
            {
                var list = FindContainingCollection(RootBlocks, target);
                if (list != null)
                {
                    int idx = list.IndexOf(target);
                    if (idx > 0) list.Move(idx, idx - 1);
                }
            }
        }

        private void OnMoveBlockDownClick(object? sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is ScratchBlock target)
            {
                var list = FindContainingCollection(RootBlocks, target);
                if (list != null)
                {
                    int idx = list.IndexOf(target);
                    if (idx >= 0 && idx < list.Count - 1) list.Move(idx, idx + 1);
                }
            }
        }

        private void OnDeleteBlockClick(object? sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is ScratchBlock target)
            {
                var list = FindContainingCollection(RootBlocks, target);
                list?.Remove(target);
            }
        }

        private ObservableCollection<ScratchBlock>? FindContainingCollection(ObservableCollection<ScratchBlock> current, ScratchBlock target)
        {
            if (current.Contains(target)) return current;
            foreach (var item in current)
            {
                var found = FindContainingCollection(item.Children, target);
                if (found != null) return found;
            }
            return null;
        }

        private ScratchBlock CreateDefaultBlock(BlockType type) => type switch
        {
            BlockType.SetSpritePosition => new ScratchBlock { Type = type, SpriteIndex = 0, Value1 = 120, Value2 = 112 },
            BlockType.SetSpriteTile => new ScratchBlock { Type = type, SpriteIndex = 0, Value1 = 1, Value2 = 0 },
            BlockType.MoveX or BlockType.MoveY => new ScratchBlock { Type = type, SpriteIndex = 0, Value1 = 2 },
            _ => new ScratchBlock { Type = type, Value1 = 1 }
        };

        private void OnOpenTileEditorClick(object? sender, RoutedEventArgs e)
        {
			   EnsureProjectRomLoaded();
            DebugWindowManager.OpenDebugWindow(DebugWindow.TileEditor);
        }

		  private void OnOpenPaletteViewerClick(object? sender, RoutedEventArgs e)
		  {
			  EnsureProjectRomLoaded();
			  DebugWindowManager.OpenDebugWindow(DebugWindow.PaletteViewer);
		  }

		  private void EnsureProjectRomLoaded()
		  {
			  string target = (TargetComboBox.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "NES_NTSC";
			  int mapper = int.Parse((MapperComboBox.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "0");

			  // Builds and loads the initial ROM if not yet running so Tile/Palette editors attach to it
			  string generatedAsm = _transpiler.Transpile(RootBlocks, mapper);
			  _builder.BuildAndBootRom(target, mapper, generatedAsm);
		  }
		 
        private void OnBuildAndRunClick(object? sender, RoutedEventArgs e)
        {
            try
            {
                string target = (TargetComboBox.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "NES_NTSC";
                int mapper = int.Parse((MapperComboBox.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "0");

                string generatedAsm = _transpiler.Transpile(RootBlocks, mapper);
                string outPath = _builder.BuildAndBootRom(target, mapper, generatedAsm);
                StatusText.Text = $"Built & booted: {outPath}";
            }
            catch (Exception ex)
            {
                StatusText.Text = $"Build error: {ex.Message}";
            }
        }
    }
}
