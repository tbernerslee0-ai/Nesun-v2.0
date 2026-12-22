using System;
using System.IO;
using System.Text;
using Mesen.Interop;

namespace Nesun.RomCreator
{
    public class RomBuilderService
    {
        // Track whether a project ROM is already active in the emulator core
        private bool _hasActiveProjectRom = false;
        private int _lastMapper = -1;

        public string BuildAndBootRom(string target, int mapper, string scratchGeneratedAsm)
        {
            int prgBanks16k = (mapper == 0) ? 2 : 4;
            int chrBanks8k = (mapper == 0) ? 1 : 2;
            int totalChrSize = chrBanks8k * 8192;

            // 1. Capture live CHR-ROM and Palette edits from Mesen's editors (if active)
            byte[] chrRom = CaptureChrData(totalChrSize, mapper);
            byte[] paletteData = CapturePaletteData();

            // 2. Build 16-byte iNES 2.0 header
            byte[] header = BuildInes2Header(target, mapper, prgBanks16k, chrBanks8k);

            // 3. Build 6502 assembly with the captured 32-byte palette baked into startup
            string fullAsm = BuildAssemblySource(target, mapper, scratchGeneratedAsm, paletteData);

            // 4. Assemble 6502 code ($8000 for Mapper 0, $C000 fixed bank for Mapper 4/256)
            ushort baseAddr = (ushort)((mapper == 0) ? 0x8000 : 0xC000);
            byte[] assembledCode = DebugApi.AssembleCode(CpuType.Nes, fullAsm, baseAddr);

            if (assembledCode.Length > 16380)
            {
                throw new InvalidOperationException("Generated code exceeds 16KB bank limit.");
            }

            // 5. Populate PRG-ROM and write hardware vectors
            int totalPrgSize = prgBanks16k * 16384;
            byte[] prgRom = new byte[totalPrgSize];
            Array.Fill(prgRom, (byte)0xFF);

            int codeOffset = (mapper == 0) ? 0 : (totalPrgSize - 16384);
            Array.Copy(assembledCode, 0, prgRom, codeOffset, assembledCode.Length);

            WriteVector(prgRom, totalPrgSize - 6, baseAddr);               // NMI ($FFFA)
            WriteVector(prgRom, totalPrgSize - 4, (ushort)(baseAddr + 3)); // RESET ($FFFC)
            WriteVector(prgRom, totalPrgSize - 2, baseAddr);               // IRQ ($FFFE)

            // 6. Write combined .nes file and boot it in Nesun
            string tempRomPath = Path.Combine(Path.GetTempPath(), $"nesun_project_{mapper}.nes");
            using (FileStream fs = new FileStream(tempRomPath, FileMode.Create, FileAccess.Write))
            {
                fs.Write(header, 0, header.Length);
                fs.Write(prgRom, 0, prgRom.Length);
                fs.Write(chrRom, 0, chrRom.Length);
            }

            EmuApi.LoadRom(tempRomPath);
            _hasActiveProjectRom = true;
            _lastMapper = mapper;

            return tempRomPath;
        }

        private byte[] CaptureChrData(int expectedSize, int mapper)
        {
            byte[] chrBuffer = new byte[expectedSize];

            // Only read from DebugApi if our project ROM is already running on the same mapper
            if (_hasActiveProjectRom && _lastMapper == mapper)
            {
                byte[] liveChr = DebugApi.GetMemoryState(MemoryType.NesChrRom);
                if (liveChr != null && liveChr.Length > 0)
                {
                    int copyLen = Math.Min(liveChr.Length, expectedSize);
                    Array.Copy(liveChr, 0, chrBuffer, 0, copyLen);
                }
            }

            return chrBuffer;
        }

        private byte[] CapturePaletteData()
        {
            // Default 32-byte NES palette ($3F00-$3F0F background, $3F10-$3F1F sprites)
            byte[] defaultPalette = new byte[]
            {
                0x0F, 0x30, 0x16, 0x27,  0x0F, 0x1A, 0x2A, 0x3A,
                0x0F, 0x12, 0x22, 0x32,  0x0F, 0x00, 0x10, 0x20,
                0x0F, 0x30, 0x16, 0x27,  0x0F, 0x1A, 0x2A, 0x3A,
                0x0F, 0x12, 0x22, 0x32,  0x0F, 0x00, 0x10, 0x20
            };

            if (_hasActiveProjectRom)
            {
                byte[] livePal = DebugApi.GetMemoryState(MemoryType.NesPaletteRam);
                if (livePal != null && livePal.Length >= 32)
                {
                    byte[] result = new byte[32];
                    for (int i = 0; i < 32; i++)
                    {
                        result[i] = (byte)(livePal[i] & 0x3F);
                    }
                    return result;
                }
            }

            return defaultPalette;
        }

        private byte[] BuildInes2Header(string target, int mapper, int prgBanks16k, int chrBanks8k)
        {
            byte[] header = new byte[16];
            header[0] = 0x4E; header[1] = 0x45; header[2] = 0x53; header[3] = 0x1A;
            header[4] = (byte)(prgBanks16k & 0xFF);
            header[5] = (byte)(chrBanks8k & 0xFF);
            header[6] = (byte)(((mapper & 0x0F) << 4) | 0x01);

            bool isVtxx = target.StartsWith("VT", StringComparison.OrdinalIgnoreCase);
            byte consoleBits = isVtxx ? (byte)0x03 : (byte)0x00;
            header[7] = (byte)((mapper & 0xF0) | 0x08 | consoleBits);
            header[8] = (byte)((mapper >> 8) & 0x0F);
            header[12] = (byte)(target == "NES_PAL" ? 0x01 : 0x00);

            if (isVtxx)
            {
                header[13] = (byte)(target == "VT09" ? 0x04 : 0x03);
            }

            return header;
        }

        private string BuildAssemblySource(string target, int mapper, string scratchGeneratedAsm, byte[] palette32)
        {
            StringBuilder sb = new StringBuilder();

            sb.AppendLine("JMP NmiHandler");

            // Reset Initialization
            sb.AppendLine("SEI");
            sb.AppendLine("CLD");
            sb.AppendLine("LDX #$40");
            sb.AppendLine("STX $4017");
            sb.AppendLine("LDX #$FF");
            sb.AppendLine("TXS");
            sb.AppendLine("INX");
            sb.AppendLine("STX $2000");
            sb.AppendLine("STX $2001");
            sb.AppendLine("STX $4010");

            if (mapper == 4)
            {
                sb.AppendLine("STA $E000");
                sb.AppendLine("LDA #$06");
                sb.AppendLine("STA $8000");
                sb.AppendLine("LDA #$00");
                sb.AppendLine("STA $8001");
            }
            else if (mapper == 256)
            {
                sb.AppendLine("LDA #$00");
                sb.AppendLine("STA $4100");
                sb.AppendLine("STA $4105");
                sb.AppendLine("STA $4107");
                sb.AppendLine("LDA #$01");
                sb.AppendLine("STA $4108");
            }

            sb.AppendLine("VBlankWait1:");
            sb.AppendLine("BIT $2002");
            sb.AppendLine("BPL VBlankWait1");
            sb.AppendLine("VBlankWait2:");
            sb.AppendLine("BIT $2002");
            sb.AppendLine("BPL VBlankWait2");

            // Upload all 32 bytes of captured Background + Sprite palettes into $3F00-$3F1F
            sb.AppendLine("BIT $2002"); // Reset PPU address latch
            sb.AppendLine("LDA #$3F");
            sb.AppendLine("STA $2006");
            sb.AppendLine("LDA #$00");
            sb.AppendLine("STA $2006");

            for (int i = 0; i < 32; i++)
            {
                sb.AppendLine($"LDA #${palette32[i]:X2}");
                sb.AppendLine("STA $2007");
            }

            // Enable NMI and rendering
            sb.AppendLine("LDA #%10000000");
            sb.AppendLine("STA $2000");
            sb.AppendLine("LDA #%00011110");
            sb.AppendLine("STA $2001");

            sb.AppendLine("MainLoop:");
            sb.AppendLine("JMP MainLoop");

            // 60Hz NMI Handler
            sb.AppendLine("NmiHandler:");
            sb.AppendLine("PHA");
            sb.AppendLine("TXA");
            sb.AppendLine("PHA");
            sb.AppendLine("TYA");
            sb.AppendLine("PHA");

            if (!string.IsNullOrWhiteSpace(scratchGeneratedAsm))
            {
                sb.AppendLine(scratchGeneratedAsm);
            }

            // OAM Sprite DMA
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
