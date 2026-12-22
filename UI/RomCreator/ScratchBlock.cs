using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace Nesun.RomCreator
{
    public enum BlockType
    {
        WhenButtonPressed,
        MoveX,
        MoveY,
        SetSpritePosition,
        SetSpriteTile,
        SwitchPrgBank,
        SwitchChrBank
    }

    public enum NesButton
    {
        A = 0x80,
        B = 0x40,
        Select = 0x20,
        Start = 0x10,
        Up = 0x08,
        Down = 0x04,
        Left = 0x02,
        Right = 0x01
    }

    public class ScratchBlock
    {
        public BlockType Type { get; set; }
        public int SpriteIndex { get; set; } = 0;
        public int Value1 { get; set; }
        public int Value2 { get; set; }
        public NesButton Button { get; set; } = NesButton.Right;

        // ObservableCollection so adding/removing child blocks updates the UI live
        public ObservableCollection<ScratchBlock> Children { get; set; } = new ObservableCollection<ScratchBlock>();

        // Static dropdown sources for ComboBoxes inside cards
        public static IEnumerable<NesButton> AllButtons => Enum.GetValues<NesButton>();
        public static IEnumerable<BlockType> ChildBlockTypes => new[]
        {
            BlockType.MoveX,
            BlockType.MoveY,
            BlockType.SetSpritePosition,
            BlockType.SetSpriteTile,
            BlockType.SwitchPrgBank,
            BlockType.SwitchChrBank
        };

        // Scratch-style category colors
        public string CardColor => Type switch
        {
            BlockType.WhenButtonPressed => "#D9A400", // Events (Gold)
            BlockType.MoveX or BlockType.MoveY or BlockType.SetSpritePosition => "#3B82F6", // Motion (Blue)
            BlockType.SetSpriteTile => "#8B5CF6", // Looks (Purple)
            BlockType.SwitchPrgBank or BlockType.SwitchChrBank => "#EA580C", // Hardware/Mapper (Orange)
            _ => "#4B5563"
        };

        public string DisplayTitle => Type switch
        {
            BlockType.WhenButtonPressed => "If Button Pressed",
            BlockType.MoveX => "Change X by",
            BlockType.MoveY => "Change Y by",
            BlockType.SetSpritePosition => "Go to X / Y",
            BlockType.SetSpriteTile => "Set Tile & Palette",
            BlockType.SwitchPrgBank => "Switch PRG Bank",
            BlockType.SwitchChrBank => "Switch CHR Bank",
            _ => Type.ToString()
        };

        // UI visibility helpers for parameter fields
        public bool IsEventBlock => Type == BlockType.WhenButtonPressed;
        public bool UsesSprite => Type is BlockType.MoveX or BlockType.MoveY or BlockType.SetSpritePosition or BlockType.SetSpriteTile;
        public bool UsesValue1 => Type != BlockType.WhenButtonPressed;
        public bool UsesValue2 => Type is BlockType.SetSpritePosition or BlockType.SetSpriteTile;
    }
}
