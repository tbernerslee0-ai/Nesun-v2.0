#include "pch.h"
#include "NES/Mappers/VTxx/OneBus.h"
#include "NES/NesConsole.h"
#include "NES/NesCpu.h"
#include "Utilities/Serializer.h"

void OneBus::InitMapper()
{
    memset(_reg4100, 0, sizeof(_reg4100));
    memset(_mmc3Reg, 0, sizeof(_mmc3Reg));
    _reg4100[0x07] = 0x00; // Default PRG bank 0
    _reg4100[0x08] = 0x01; // Default PRG bank 1
    _reg4100[0x09] = 0xFE; // Second-to-last bank
    _reg4100[0x0A] = 0x00; // Outer bank offset

    AddRegisterRange(0x4100, 0x410F, MemoryOperation::Write);
    UpdateState();
}

void OneBus::Reset(bool softReset)
{
    InitMapper();
}

uint32_t OneBus::GetUnifiedAddress(uint32_t innerBank, bool isChr)
{
    // Combine outer bank ($4100 / $410A) with inner bank register
    uint32_t outerBank = ((_reg4100[0x00] & 0xF0) << 4) | (_reg4100[0x0A] & 0x0F);
    uint8_t mask = isChr ? 0xFF : (0x3F >> (_reg4100[0x0B] & 0x07));
    return ((outerBank << 4) | (innerBank & mask));
}

void OneBus::UpdateState()
{
    // PRG Bank Mapping ($8000-$FFFF)
    bool prgMode = (_mmc3Ctrl & 0x40) != 0;
    uint32_t bank0 = GetUnifiedAddress(_reg4100[0x07], false);
    uint32_t bank1 = GetUnifiedAddress(_reg4100[0x08], false);
    uint32_t bank2 = GetUnifiedAddress(_reg4100[0x09], false);
    uint32_t bankLast = GetUnifiedAddress(0xFF, false);

    SelectPrgPage(0, prgMode ? bank2 : bank0);
    SelectPrgPage(1, bank1);
    SelectPrgPage(2, prgMode ? bank0 : bank2);
    SelectPrgPage(3, bankLast);

    // CHR Bank Mapping (1KB pages fetched from unified PRG-ROM if no dedicated CHR-ROM)
    bool chrMode = (_mmc3Ctrl & 0x80) != 0;
    uint8_t c[8] = {
        (uint8_t)(_reg4100[0x02] & 0xFE), (uint8_t)(_reg4100[0x02] | 0x01),
        (uint8_t)(_reg4100[0x03] & 0xFE), (uint8_t)(_reg4100[0x03] | 0x01),
        _reg4100[0x04], _reg4100[0x05], _reg4100[0x06], _reg4100[0x01]
    };

    for (int i = 0; i < 8; i++) {
        uint8_t slot = chrMode ? (i ^ 0x04) : i;
        uint32_t chrPage = GetUnifiedAddress(c[i], true);
        // Point CHR reads directly into unified PRG-ROM space
        SetCpuMemoryMapping(0x0000, 0x0000, 0, PrgMemoryType::PrgRom, MemoryAccessType::Read);
        SelectChrPage(slot, chrPage, ChrMemoryType::ChrRom);
    }

    // Mirroring ($4106 bit 0)
    SetMirroringType((_reg4100[0x06] & 0x01) ? MirroringType::Horizontal : MirroringType::Vertical);
}

void OneBus::WriteRegister(uint16_t addr, uint8_t value)
{
    if (addr >= 0x4100 && addr <= 0x410F) {
        _reg4100[addr & 0x0F] = value;
        if ((addr & 0x0F) == 0x01) {
            _irqLatch = value;
        } else if ((addr & 0x0F) == 0x02) {
            _irqReload = true;
        } else if ((addr & 0x0F) == 0x03) {
            _irqEnabled = false;
            _console->GetCpu()->ClearIrqSource(IRQSource::External);
        } else if ((addr & 0x0F) == 0x04) {
            _irqEnabled = true;
        }
        UpdateState();
    } else if (addr >= 0x8000 && (_reg4100[0x0B] & 0x08) == 0) {
        // Forward standard MMC3 writes when FWEN ($410B bit 3) is 0
        switch (addr & 0xE001) {
            case 0x8000: _mmc3Ctrl = value; break;
            case 0x8001: {
                uint8_t reg = _mmc3Ctrl & 0x07;
                if (reg < 6) _reg4100[0x01 + reg] = value;
                else _reg4100[0x07 + (reg - 6)] = value;
                break;
            }
            case 0xA000: _reg4100[0x06] = value & 0x01; break;
            case 0xC000: _irqLatch = value; break;
            case 0xC001: _irqReload = true; break;
            case 0xE000:
                _irqEnabled = false;
                _console->GetCpu()->ClearIrqSource(IRQSource::External);
                break;
            case 0xE001: _irqEnabled = true; break;
        }
        UpdateState();
    }
}

void OneBus::NotifyVramAddressChange(uint16_t addr)
{
    // Standard A12 rising-edge scanline counter
    if ((addr & 0x1000) && !(_lastVramAddr & 0x1000)) {
        if (_irqCounter == 0 || _irqReload) {
            _irqCounter = _irqLatch;
            _irqReload = false;
        } else {
            _irqCounter--;
        }
        if (_irqCounter == 0 && _irqEnabled) {
            _console->GetCpu()->SetIrqSource(IRQSource::External);
        }
    }
    _lastVramAddr = addr;
}

void OneBus::Serialize(Serializer& s)
{
    BaseMapper::Serialize(s);
    SVArray(_reg4100, 16);
    SVArray(_mmc3Reg, 8);
    SV(_mmc3Ctrl);
    SV(_irqLatch);
    SV(_irqCounter);
    SV(_irqReload);
    SV(_irqEnabled);
}
