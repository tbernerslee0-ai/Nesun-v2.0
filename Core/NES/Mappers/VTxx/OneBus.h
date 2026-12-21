#pragma once
#include "pch.h"
#include "NES/BaseMapper.h"

class OneBus : public BaseMapper
{
private:
    uint8_t _reg4100[16] = {};
    uint8_t _mmc3Reg[8] = {};
    uint8_t _mmc3Ctrl = 0;
    uint8_t _irqLatch = 0;
    uint8_t _irqCounter = 0;
    bool _irqReload = false;
    bool _irqEnabled = false;

    void UpdateState();
    uint32_t GetUnifiedAddress(uint32_t addr, bool isChr);

protected:
    uint16_t GetPrgPageSize() override { return 0x2000; } // 8KB pages
    uint16_t GetChrPageSize() override { return 0x0400; } // 1KB pages
    uint16_t RegisterStartAddress() override { return 0x4100; }
    uint16_t RegisterEndAddress() override { return 0xFFFF; }

    void InitMapper() override;
    void Reset(bool softReset) override;
    void WriteRegister(uint16_t addr, uint8_t value) override;
    void Serialize(Serializer& s) override;

public:
    void NotifyVramAddressChange(uint16_t addr) override;
};
