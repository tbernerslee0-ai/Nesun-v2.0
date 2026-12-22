using System;
using System.Collections.Generic;
using System.Text;

namespace Nesun.RomCreator
{
    public class BlockTranspiler
    {
        private int _labelCounter = 0;

        public string Transpile(IEnumerable<ScratchBlock> blocks, int mapper)
        {
            _labelCounter = 0;
            StringBuilder sb = new StringBuilder();

            // 1. Read Controller 1 state into Zero Page $00 once per frame
            sb.AppendLine(EmitControllerRead());

            // 2. Emit assembly for each top-level block
            foreach (ScratchBlock block in blocks)
            {
                EmitBlock(sb, block, mapper);
            }

            return sb.ToString();
        }

        private string EmitControllerRead()
        {
            // Strobes $4016 and shifts all 8 buttons into Zero Page $00
            // Bit layout: A(7) B(6) Select(5) Start(4) Up(3) Down(2) Left(1) Right(0)
            return @"
                LDA #$01
                STA $4016
                STA $00
                LSR A
                STA $4016
            ReadJoyLoop:
                LDA $4016
                LSR A
                ROL $00
                BCC ReadJoyLoop
            ";
        }

        private void EmitBlock(StringBuilder sb, ScratchBlock block, int mapper)
        {
            // OAM base address for SpriteIndex (0..63): $0200 + (index * 4)
            int oamBase = 0x0200 + ((block.SpriteIndex & 0x3F) * 4);
            string oamY = $"${oamBase:X4}";
            string oamTile = $"${(oamBase + 1):X4}";
            string oamAttr = $"${(oamBase + 2):X4}";
            string oamX = $"${(oamBase + 3):X4}";

            switch (block.Type)
            {
                case BlockType.WhenButtonPressed:
                {
                    string skipLabel = $"SkipBtn_{_labelCounter++}";
                    byte mask = (byte)block.Button;

                    sb.AppendLine($"LDA $00");
                    sb.AppendLine($"AND #${mask:X2}");
                    sb.AppendLine($"BEQ {skipLabel}");

                    foreach (ScratchBlock child in block.Children)
                    {
                        EmitBlock(sb, child, mapper);
                    }

                    sb.AppendLine($"{skipLabel}:");
                    break;
                }

                case BlockType.MoveX:
                {
                    byte delta = unchecked((byte)block.Value1);
                    sb.AppendLine($"LDA {oamX}");
                    sb.AppendLine($"CLC");
                    sb.AppendLine($"ADC #${delta:X2}");
                    sb.AppendLine($"STA {oamX}");
                    break;
                }

                case BlockType.MoveY:
                {
                    byte delta = unchecked((byte)block.Value1);
                    sb.AppendLine($"LDA {oamY}");
                    sb.AppendLine($"CLC");
                    sb.AppendLine($"ADC #${delta:X2}");
                    sb.AppendLine($"STA {oamY}");
                    break;
                }

                case BlockType.SetSpritePosition:
                {
                    byte x = (byte)(block.Value1 & 0xFF);
                    byte y = (byte)(block.Value2 & 0xFF);
                    sb.AppendLine($"LDA #${x:X2}");
                    sb.AppendLine($"STA {oamX}");
                    sb.AppendLine($"LDA #${y:X2}");
                    sb.AppendLine($"STA {oamY}");
                    break;
                }

                case BlockType.SetSpriteTile:
                {
                    byte tileId = (byte)(block.Value1 & 0xFF);
                    byte palette = (byte)(block.Value2 & 0x03);
                    sb.AppendLine($"LDA #${tileId:X2}");
                    sb.AppendLine($"STA {oamTile}");
                    sb.AppendLine($"LDA #${palette:X2}");
                    sb.AppendLine($"STA {oamAttr}");
                    break;
                }

                case BlockType.SwitchPrgBank:
                {
                    byte bank = (byte)(block.Value1 & 0xFF);
                    EmitSwitchPrgBank(sb, mapper, bank);
                    break;
                }

                case BlockType.SwitchChrBank:
                {
                    byte bank = (byte)(block.Value1 & 0xFF);
                    EmitSwitchChrBank(sb, mapper, bank);
                    break;
                }
            }
        }

        private void EmitSwitchPrgBank(StringBuilder sb, int mapper, byte bank)
        {
            if (mapper == 4)
            {
                // MMC3: Register 6 ($8000 = $06) swaps 8KB PRG bank at $8000-$9FFF
                sb.AppendLine("LDA #$06");
                sb.AppendLine("STA $8000");
                sb.AppendLine($"LDA #${bank:X2}");
                sb.AppendLine("STA $8001");
            }
            else if (mapper == 256)
            {
                // OneBus (VTxx / Mapper 256): $4107 sets 8KB PRG bank at $8000-$9FFF
                sb.AppendLine($"LDA #${bank:X2}");
                sb.AppendLine("STA $4107");
            }
            // Mapper 0 (NROM) has fixed 32KB PRG, so SwitchPrgBank is safely a no-op
        }

        private void EmitSwitchChrBank(StringBuilder sb, int mapper, byte bank)
        {
            if (mapper == 4)
            {
                // MMC3: Register 0 ($8000 = $00) swaps 2KB CHR bank at PPU $0000-$07FF
                sb.AppendLine("LDA #$00");
                sb.AppendLine("STA $8000");
                sb.AppendLine($"LDA #${bank:X2}");
                sb.AppendLine("STA $8001");
            }
            else if (mapper == 256)
            {
                // OneBus (VTxx / Mapper 256): $2016 sets 2KB CHR bank at PPU $0000-$07FF
                sb.AppendLine($"LDA #${bank:X2}");
                sb.AppendLine("STA $2016");
            }
        }
    }
}
