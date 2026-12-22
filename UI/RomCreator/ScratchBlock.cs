using System.Collections.Generic;

namespace Nesun.RomCreator
{
    public enum BlockType
    {
        WhenButtonPressed, // C-block (executes Children if controller bit is set)
        MoveX,             // Adds signed/unsigned offset to Sprite X
        MoveY,             // Adds signed/unsigned offset to Sprite Y
        SetSpritePosition, // Sets exact X and Y coordinates
        SetSpriteTile,     // Sets Tile ID and Palette (0-3)
        SwitchPrgBank,     // Switches PRG bank (Mapper 4 MMC3 or Mapper 256 OneBus)
        SwitchChrBank      // Switches CHR bank (Mapper 4 MMC3 or Mapper 256 OneBus)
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
        public int SpriteIndex { get; set; } = 0; // 0..63
        public int Value1 { get; set; }           // X, delta, Tile ID, or Bank #
        public int Value2 { get; set; }           // Y or Palette #
        public NesButton Button { get; set; } = NesButton.Right;

        // Nested blocks inside C-blocks like "When [Button] Pressed"
        public List<ScratchBlock> Children { get; set; } = new List<ScratchBlock>();
    }
}
