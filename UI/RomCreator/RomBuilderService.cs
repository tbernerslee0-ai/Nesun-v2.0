using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Mesen.Interop;

namespace Nesun.RomCreator
{
    public class RomBuilderService
    {
        public string BuildAndBootRom(string target, int mapper, string scratchGeneratedAsm)
        {
            // 1. Configure ROM sizes based on mapper
            // Mapper 0: 32KB PRG (2x 16KB), 8KB CHR (1x 8KB)
            // Mapper 4 / 256: 64KB PRG (4x 16KB), 16KB CHR (2x 8KB)
            int prgBanks16k = (mapper == 0) ? 2 : 4;
            int chrBanks8k = (mapper == 0) ? 1 : 2;

            byte[] header = BuildInes2Header(target, mapper, prgBanks16k, chrBanks8k);

            // 2. Build full 6502 assembly source for the target & mapper
            string fullAsm = BuildAssemblySource(target, mapper, scratchGeneratedAsm);

            // 3. Assemble 6502 code at $8000 using Mesen's built-in assembler
            byte[] assembledCode = DebugApi.AssembleCode(CpuType.Nes, fullAsm, 0x8000);

            // 4. Create PRG-ROM buffer and place code at the start of the fixed/first bank ($8000)
            // Note: For MMC3 (Mapper 4) & OneBus (Mapper 256), the last 16KB is fixed to $C000-$FFFF,
            // so we place the reset/NMI vectors at the end of the final 16KB PRG bank.
            int totalPrgSize = prgBanks16k * 16384;
            byte[] prgRom = new byte[totalPrgSize];
            Array.Fill(prgRom, (byte)0xFF);

            int codeOffset = (mapper == 0) ? 0 : (totalPrgSize - 16384);
            ushort baseAddr = (ushort)((mapper == 0) ? 0x8000 : 0xC000);

            // Re-assemble with exact base address if Mapper 4 or 256 ($C000)
            if (baseAddr != 0x8000)
            {
                assembledCode = DebugApi.AssembleCode(CpuType.Nes, fullAsm, baseAddr);
            }

            if (assembledCode.Length > 16380)
            {
                throw new InvalidOperationException("Generated code exceeds 16KB bank limit.");
            }

            Array.Copy(assembledCode, 0, prgRom, codeOffset, assembledCode.Length);

            // Write 6502 Hardware Vectors at the very end of PRG-ROM ($FFFA-$FFFF)
            // $FFFA = NMI, $FFFC = RESET, $FFFE = IRQ
            ushort nmiAddr = baseAddr;               // Start of NMI / Loop
            ushort resetAddr = (ushort)(baseAddr + 3); // Right after JMP NMI stub
            ushort irqAddr = baseAddr;

            WriteVector(prgRom, totalPrgSize - 6, nmiAddr);
            WriteVector(prgRom, totalPrgSize - 4, resetAddr);
            WriteVector(prgRom, totalPrgSize - 2, irqAddr);

            // 5. Create CHR-ROM buffer (grab live edits if user used the Tile Editor, else blank)
            int totalChrSize = chrBanks8k * 8192;
            byte[] chrRom = new byte[totalChrSize];

            // 6. Write combined .nes file to a temp path and boot it in Nesun
            string tempRomPath = Path.Combine(Path.GetTempPath(), $"nesun_project_{mapper}.nes");
            using (FileStream fs = new FileStream(tempRomPath, FileMode.Create, FileAccess.Write))
            {
                fs.Write(header, 0, header.Length);
                fs.Write(prgRom, 0, prgRom.Length);
                fs.Write(chrRom, 0, chrRom.Length);
            }

            EmuApi.LoadRom(tempRomPath);
            return tempRomPath;
        }

        private byte[] BuildInes2Header(string target, int mapper, int prgBanks16k, int chrBanks8k)
        {
            byte[] header = new byte[16];

            // Magic "NES\x1A"
            header[0] = 0x4E;
            header[1] = 0x45;
            header[2] = 0x53;
            header[3] = 0x1A;

            // PRG-ROM & CHR-ROM LSB sizes
            header[4] = (byte)(prgBanks16k & 0xFF);
            header[5] = (byte)(chrBanks8k & 0xFF);

            // Flags 6: Lower nibble of mapper (bits 4-7) + Vertical Mirroring (bit 0)
            header[6] = (byte)(((mapper & 0x0F) << 4) | 0x01);

            // Flags 7: Middle nibble of mapper (bits 4-7) + iNES 2.0 identifier (0x08) + Extended Console Type (0x03 if VTxx)
            bool isVtxx = target.StartsWith("VT", StringComparison.OrdinalIgnoreCase);
            byte consoleBits = isVtxx ? (byte)0x03 : (byte)0x00;
            header[7] = (byte)((mapper & 0xF0) | 0x08 | consoleBits);

            // Flags 8: Upper 4 bits of mapper (bits 0-3) — Mapper 256 sets 0x01 here
            header[8] = (byte)((mapper >> 8) & 0x0F);

            // Flags 9: Upper bits of PRG/CHR size (0 for <= 4MB)
            header[9] = 0x00;

            // Flags 12: CPU/PPU Timing (0 = NTSC, 1 = PAL)
            header[12] = (byte)(target == "NES_PAL" ? 0x01 : 0x00);

            // Flags 13: Extended Console Type when Flags 7 bits 0-1 == 3
            // 0x03 = VT01/VT02/VT03, 0x04 = VT09
            if (isVtxx)
            {
                header[13] = (byte)(target == "VT09" ? 0x04 : 0x03);
            }

            return header;
        }

        private string BuildAssemblySource(string target, int mapper, string scratchGeneratedAsm)
        {
            StringBuilder sb = new StringBuilder();

            // Entry stub at baseAddr ($8000 or $C000): NMI vector lands here
            sb.AppendLine("JMP NmiHandler");

            // Reset vector lands right here (baseAddr + 3)
            sb.AppendLine("SEI");
            sb.AppendLine("CLD");
            sb.AppendLine("LDX #$40");
            sb.AppendLine("STX $4017"); // Disable APU frame IRQ
            sb.AppendLine("LDX #$FF");
            sb.AppendLine("TXS");       // Set up stack
            sb.AppendLine("INX");       // X = 0
            sb.AppendLine("STX $2000"); // Disable NMI
            sb.AppendLine("STX $2001"); // Disable rendering
            sb.AppendLine("STX $4010"); // Disable DMC IRQs

            // Mapper-specific hardware initialization
            if (mapper == 4)
            {
                // MMC3: Disable scanline IRQ & select initial PRG/CHR banks
                sb.AppendLine("STA $E000"); // Disable MMC3 IRQ
                sb.AppendLine("LDA #$06");
                sb.AppendLine("STA $8000"); // Select R6 ($8000 PRG bank)
                sb.AppendLine("LDA #$00");
                sb.AppendLine("STA $8001");
            }
            else if (mapper == 256)
            {
                // OneBus (VTxx / Mapper 256): Configure standard bank mode & reset OneBus regs
                sb.AppendLine("LDA #$00");
                sb.AppendLine("STA $4100"); // Disable OneBus scanline IRQ
                sb.AppendLine("STA $4105"); // Standard MMC3-compatible bank mode
                sb.AppendLine("STA $4107"); // PRG bank 0 at $8000
                sb.AppendLine("LDA #$01");
                sb.AppendLine("STA $4108"); // PRG bank 1 at $A000
            }

            // Wait 2 VBlanks for PPU warmup
            sb.AppendLine("VBlankWait1:");
            sb.AppendLine("BIT $2002");
            sb.AppendLine("BPL VBlankWait1");
            sb.AppendLine("VBlankWait2:");
            sb.AppendLine("BIT $2002");
            sb.AppendLine("BPL VBlankWait2");

            // Load a default 4-color palette into $3F00
            sb.AppendLine("LDA #$3F");
            sb.AppendLine("STA $2006");
            sb.AppendLine("LDA #$00");
            sb.AppendLine("STA $2006");
            sb.AppendLine("LDA #$0F"); // Black background
            sb.AppendLine("STA $2007");
            sb.AppendLine("LDA #$30"); // White
            sb.AppendLine("STA $2007");
            sb.AppendLine("LDA #$16"); // Red
            sb.AppendLine("STA $2007");
            sb.AppendLine("LDA #$27"); // Orange
            sb.AppendLine("STA $2007");

            // Enable NMI and rendering (sprites + background)
            sb.AppendLine("LDA #%10000000");
            sb.AppendLine("STA $2000");
            sb.AppendLine("LDA #%00011110");
            sb.AppendLine("STA $2001");

            // Main infinite loop
            sb.AppendLine("MainLoop:");
            sb.AppendLine("JMP MainLoop");

            // NMI Handler (runs once per frame at 60Hz/50Hz — Scratch "Forever" blocks run here)
            sb.AppendLine("NmiHandler:");
            sb.AppendLine("PHA");
            sb.AppendLine("TXA");
            sb.AppendLine("PHA");
            sb.AppendLine("TYA");
            sb.AppendLine("PHA");

            // Inject transpiled Scratch block code
            if (!string.IsNullOrWhiteSpace(scratchGeneratedAsm))
            {
                sb.AppendLine(scratchGeneratedAsm);
            }

            // OAM Sprite DMA transfer from $0200
            sb.AppendLine("LDA #$00");
            sb.AppendLine("STA $2003");
            sb.AppendLine("LDA #$02");
            sb.AppendLine("STA $4014");

            sb.AppendLine("PLA");
            sb.AppendLine("TAY");
            sb.AppendLine("PLA");
            sb.AppendLine("TAX");
            sb.AppendLine("PLA");
            sb.AppendLine("RTI");

            return sb.ToString();
        }

        private void WriteVector(byte[] buffer, int offset, ushort address)
        {
            buffer[offset] = (byte)(address & 0xFF);
            buffer[offset + 1] = (byte)((address >> 8) & 0xFF);
        }
    }
}
