#include "wsr_wii_runtime.hpp"

#include <algorithm>
#include <iomanip>
#include <limits>
#include <sstream>
#include <stdexcept>
#include <string>

namespace wsr::runtime
{
namespace
{
constexpr std::uint32_t kMem1Size = 24 * 1024 * 1024;
constexpr std::uint32_t kMem2Size = 64 * 1024 * 1024;
constexpr std::uint32_t kPiRegisterBase = 0xCC003000;
constexpr std::uint32_t kViRegisterBase = 0xCC002000;
constexpr std::uint32_t kViRegisterSize = 0x100;
constexpr std::uint32_t kHollywoodInterruptBase = 0xCD000030;
constexpr std::uint32_t kMiRegisterBase = 0xCC004000;
constexpr std::uint32_t kMiRegisterSize = 22 * sizeof(std::uint16_t);
constexpr std::uint32_t kMiInterruptMaskOffset = 0x1C;
constexpr std::uint32_t kMiInterruptStatusOffset = 0x1E;
constexpr std::uint32_t kDspControlBase = 0xCC00500A;
constexpr std::uint16_t kDspInterruptFlags = 0x00A8;
constexpr std::uint32_t kAiRegisterBase = 0xCD006C00;
constexpr std::uint32_t kAiRegisterSize = 8 * sizeof(std::uint32_t);
constexpr std::uint32_t kAiControlOffset = 0x00;
constexpr std::uint32_t kAiInterruptMask = 1u << 2;
constexpr std::uint32_t kAiInterrupt = 1u << 3;
constexpr std::uint32_t kAiControlReset = 1u << 5;
constexpr std::uint32_t kExiRegisterBase = 0xCD006800;
constexpr std::uint32_t kExiRegisterSize = 15 * sizeof(std::uint32_t);
constexpr std::uint32_t kExiChannelStride = 5 * sizeof(std::uint32_t);
constexpr std::uint32_t kExiControlOffset = 3 * sizeof(std::uint32_t);
constexpr std::uint32_t kExiTransferStart = 1u << 0;
constexpr std::uint32_t kExiStatusBits = (1u << 1) | (1u << 3) | (1u << 11);
constexpr std::uint32_t kDiConfigBase = 0xCD006024;
constexpr std::uint32_t kSiRegisterBase = 0xCD006400;
constexpr std::uint32_t kSiRegisterSize = 16 * sizeof(std::uint32_t);
constexpr std::uint32_t kSiCommunicationRamBase = 0xCD006480;
constexpr std::uint32_t kSiCommunicationRamSize = 128;
constexpr std::uint32_t kHollywoodClockBase = 0xCD800180;
constexpr std::uint32_t kHollywoodClockSize = 0x54;
constexpr std::uint32_t kHollywoodClockDividerOffset = 0x4C;
constexpr std::uint32_t kHollywoodClockResetOffset = 0x50;
constexpr std::uint32_t kSiCommunicationControlOffset = 0x34;
constexpr std::uint32_t kSiStatusOffset = 0x38;
constexpr std::uint32_t kSiTransferStart = 1u;
constexpr std::uint32_t kSiTransferComplete = 1u << 31;
constexpr std::uint32_t kSiTransferCompleteMask = 1u << 30;
constexpr std::uint32_t kSiReadStatusInterrupt = 1u << 28;
constexpr std::uint32_t kSiReadStatusInterruptMask = 1u << 27;
constexpr std::uint32_t kSiCommunicationStatusFlags =
    kSiTransferComplete | (1u << 29) | kSiReadStatusInterrupt;
constexpr std::uint32_t kViDisplayControlOffset = 0x02;
constexpr std::uint32_t kViFramebufferInfoOffset = 0x1C;
constexpr std::uint32_t kViDisplayEnabled = 0x0001;
constexpr std::uint32_t kVideoWidth = 640;
constexpr std::uint32_t kVideoHeight = 480;

std::uint16_t ReadBigEndian16(const std::uint8_t* data)
{
  return static_cast<std::uint16_t>((static_cast<std::uint16_t>(data[0]) << 8) | data[1]);
}

std::uint32_t ReadBigEndian32(const std::uint8_t* data)
{
  return (static_cast<std::uint32_t>(data[0]) << 24) |
         (static_cast<std::uint32_t>(data[1]) << 16) |
         (static_cast<std::uint32_t>(data[2]) << 8) |
         static_cast<std::uint32_t>(data[3]);
}

std::uint8_t ClampColor(int value)
{
  return static_cast<std::uint8_t>(std::clamp(value, 0, 255));
}

std::string FormatAddress(std::uint32_t address)
{
  std::ostringstream formatted;
  formatted << "0x" << std::hex << std::uppercase << std::setw(8)
            << std::setfill('0') << address;
  return formatted.str();
}
}

std::uint32_t ProcessorInterface::Read(std::uint32_t offset, std::uint32_t width)
{
  if (width != 4 || (offset & 3u) != 0)
    throw std::invalid_argument("PI registers require aligned 32-bit accesses.");

  switch (offset)
  {
  case 0:
    return causes_;
  case 4:
    return mask_;
  default:
    throw std::out_of_range("Unknown PI register.");
  }
}

void ProcessorInterface::Write(std::uint32_t offset, std::uint32_t width, std::uint32_t value)
{
  if (width != 4 || (offset & 3u) != 0)
    throw std::invalid_argument("PI registers require aligned 32-bit accesses.");

  switch (offset)
  {
  case 0:
    causes_ &= ~value;
    return;
  case 4:
    mask_ = value;
    return;
  default:
    throw std::out_of_range("Unknown PI register.");
  }
}

void ProcessorInterface::Raise(std::uint32_t causes)
{
  causes_ |= causes;
}

bool ProcessorInterface::InterruptPending() const
{
  return (causes_ & mask_) != 0;
}

std::uint32_t HollywoodInterruptController::Read(std::uint32_t offset, std::uint32_t width)
{
  if (width != 4 || (offset & 3u) != 0)
    throw std::invalid_argument("Hollywood interrupt registers require aligned 32-bit accesses.");

  switch (offset)
  {
  case 0:
    return causes_;
  case 4:
    return mask_;
  default:
    throw std::out_of_range("Unknown Hollywood interrupt register.");
  }
}

void HollywoodInterruptController::Write(std::uint32_t offset, std::uint32_t width,
                                          std::uint32_t value)
{
  if (width != 4 || (offset & 3u) != 0)
    throw std::invalid_argument("Hollywood interrupt registers require aligned 32-bit accesses.");

  switch (offset)
  {
  case 0:
    causes_ &= ~value;
    return;
  case 4:
    mask_ = value;
    return;
  default:
    throw std::out_of_range("Unknown Hollywood interrupt register.");
  }
}

void HollywoodInterruptController::Raise(std::uint32_t causes)
{
  causes_ |= causes;
}

bool HollywoodInterruptController::InterruptPending() const
{
  return (causes_ & mask_) != 0;
}

std::uint32_t MemoryInterface::Read(std::uint32_t offset, std::uint32_t width)
{
  if (width != 2 || (offset & 1u) != 0 || offset > kMiRegisterSize - width)
    throw std::invalid_argument("MI registers require aligned 16-bit accesses.");

  return registers_[offset / sizeof(std::uint16_t)];
}

void MemoryInterface::Write(std::uint32_t offset, std::uint32_t width,
                            std::uint32_t value)
{
  if (width != 2 || (offset & 1u) != 0 || offset > kMiRegisterSize - width)
    throw std::invalid_argument("MI registers require aligned 16-bit accesses.");

  auto& reg = registers_[offset / sizeof(std::uint16_t)];
  if (offset == kMiInterruptStatusOffset)
    reg &= static_cast<std::uint16_t>(~value);
  else
    reg = static_cast<std::uint16_t>(value);
}

void MemoryInterface::Raise(std::uint16_t causes)
{
  registers_[kMiInterruptStatusOffset / sizeof(std::uint16_t)] |= causes;
}

bool MemoryInterface::InterruptPending() const
{
  return (registers_[kMiInterruptStatusOffset / sizeof(std::uint16_t)] &
          registers_[kMiInterruptMaskOffset / sizeof(std::uint16_t)]) != 0;
}

std::uint32_t DspControl::Read(std::uint32_t offset, std::uint32_t width)
{
  if (offset != 0 || width != 2)
    throw std::invalid_argument("DSP control supports a 16-bit register access.");

  return control_;
}

void DspControl::Write(std::uint32_t offset, std::uint32_t width, std::uint32_t value)
{
  if (offset != 0 || width != 2)
    throw std::invalid_argument("DSP control supports a 16-bit register access.");

  const auto written = static_cast<std::uint16_t>(value);
  control_ &= static_cast<std::uint16_t>(~(written & kDspInterruptFlags));
  control_ = static_cast<std::uint16_t>(
      (control_ & kDspInterruptFlags) | (written & ~kDspInterruptFlags));
  control_ &= static_cast<std::uint16_t>(~0x0001u);
}

void DspControl::Raise(std::uint16_t causes)
{
  control_ |= causes & kDspInterruptFlags;
}

bool DspControl::InterruptPending() const
{
  return ((control_ & 0x0008u) != 0 && (control_ & 0x0010u) != 0) ||
         ((control_ & 0x0020u) != 0 && (control_ & 0x0040u) != 0) ||
         ((control_ & 0x0080u) != 0 && (control_ & 0x0100u) != 0);
}

std::uint32_t AudioInterface::Read(std::uint32_t offset, std::uint32_t width)
{
  if (width != 4 || (offset & 3u) != 0 || offset > kAiRegisterSize - width)
    throw std::invalid_argument("AI registers require aligned 32-bit accesses.");

  return registers_[offset / sizeof(std::uint32_t)];
}

void AudioInterface::Write(std::uint32_t offset, std::uint32_t width, std::uint32_t value)
{
  if (width != 4 || (offset & 3u) != 0 || offset > kAiRegisterSize - width)
    throw std::invalid_argument("AI registers require aligned 32-bit accesses.");

  auto& reg = registers_[offset / sizeof(std::uint32_t)];
  if (offset == kAiControlOffset)
  {
    reg = (reg & kAiInterrupt) & ~(value & kAiInterrupt);
    reg |= value & ~(kAiInterrupt | kAiControlReset);
    return;
  }

  reg = value;
}

void AudioInterface::RaiseInterrupt()
{
  registers_[kAiControlOffset / sizeof(std::uint32_t)] |= kAiInterrupt;
}

bool AudioInterface::InterruptPending() const
{
  const auto control = registers_[kAiControlOffset / sizeof(std::uint32_t)];
  return (control & (kAiInterrupt | kAiInterruptMask)) ==
         (kAiInterrupt | kAiInterruptMask);
}

std::uint32_t ExpansionInterface::Read(std::uint32_t offset, std::uint32_t width)
{
  if (width != 4 || (offset & 3u) != 0 || offset > kExiRegisterSize - width)
    throw std::invalid_argument("EXI registers require aligned 32-bit accesses.");

  return registers_[offset / sizeof(std::uint32_t)];
}

void ExpansionInterface::Write(std::uint32_t offset, std::uint32_t width,
                               std::uint32_t value)
{
  if (width != 4 || (offset & 3u) != 0 || offset > kExiRegisterSize - width)
    throw std::invalid_argument("EXI registers require aligned 32-bit accesses.");

  auto& reg = registers_[offset / sizeof(std::uint32_t)];
  if (offset % kExiChannelStride == 0)
  {
    reg = (reg & kExiStatusBits) & ~(value & kExiStatusBits);
    reg |= value & ~(kExiStatusBits);
    return;
  }

  if (offset % kExiChannelStride == kExiControlOffset)
  {
    reg = value & ~kExiTransferStart;
    if ((value & kExiTransferStart) != 0)
    {
      const auto channel = offset / kExiChannelStride;
      registers_[channel * kExiChannelStride / sizeof(std::uint32_t)] |= 1u << 3;
    }

    return;
  }

  reg = value;
}

void ExpansionInterface::Raise(std::uint32_t channel, std::uint32_t causes)
{
  if (channel >= 3)
    throw std::out_of_range("EXI channel index is out of range.");

  registers_[channel * kExiChannelStride / sizeof(std::uint32_t)] |=
      causes & kExiStatusBits;
}

bool ExpansionInterface::InterruptPending() const
{
  for (std::uint32_t channel = 0; channel < 3; ++channel)
  {
    const auto control =
        registers_[channel * kExiChannelStride / sizeof(std::uint32_t)];
    if (((control & (1u << 1)) != 0 && (control & (1u << 0)) != 0) ||
        ((control & (1u << 3)) != 0 && (control & (1u << 2)) != 0) ||
        ((control & (1u << 11)) != 0 && (control & (1u << 10)) != 0))
      return true;
  }

  return false;
}

std::uint32_t DiscInterfaceConfig::Read(std::uint32_t offset, std::uint32_t width)
{
  if (offset != 0 || width != 4)
    throw std::invalid_argument("DI configuration requires a 32-bit access.");

  return value_;
}

void DiscInterfaceConfig::Write(std::uint32_t offset, std::uint32_t width,
                                std::uint32_t value)
{
  if (offset != 0 || width != 4)
    throw std::invalid_argument("DI configuration requires a 32-bit access.");

  value_ = value;
}

std::uint32_t SerialInterface::Read(std::uint32_t offset, std::uint32_t width)
{
  if (width != 4 || (offset & 3u) != 0 || offset > kSiRegisterSize - width)
    throw std::invalid_argument("SI registers require aligned 32-bit accesses.");

  return registers_[offset / sizeof(std::uint32_t)];
}

void SerialInterface::Write(std::uint32_t offset, std::uint32_t width,
                            std::uint32_t value)
{
  if (width != 4 || (offset & 3u) != 0 || offset > kSiRegisterSize - width)
    throw std::invalid_argument("SI registers require aligned 32-bit accesses.");

  auto& reg = registers_[offset / sizeof(std::uint32_t)];
  if (offset == kSiCommunicationControlOffset)
  {
    reg = (reg & kSiCommunicationStatusFlags) &
          ~(value & kSiCommunicationStatusFlags);
    reg |= value & ~(kSiCommunicationStatusFlags | kSiTransferStart);
    if ((value & kSiTransferStart) != 0)
      reg |= kSiTransferComplete;
    return;
  }

  if (offset == kSiStatusOffset)
  {
    reg &= ~value;
    return;
  }

  reg = value;
}

bool SerialInterface::InterruptPending() const
{
  const auto communicationControl =
      registers_[kSiCommunicationControlOffset / sizeof(std::uint32_t)];
  return ((communicationControl & kSiTransferComplete) != 0 &&
          (communicationControl & kSiTransferCompleteMask) != 0) ||
         ((communicationControl & kSiReadStatusInterrupt) != 0 &&
          (communicationControl & kSiReadStatusInterruptMask) != 0);
}

std::uint32_t SerialCommunicationRam::Read(std::uint32_t offset, std::uint32_t width)
{
  if ((width != 1 && width != 2 && width != 4) ||
      offset > kSiCommunicationRamSize - width ||
      (width > 1 && offset % width != 0))
    throw std::invalid_argument("SI communication RAM requires aligned 8-, 16- or 32-bit accesses.");

  std::uint32_t value = 0;
  for (std::uint32_t index = 0; index < width; ++index)
    value = (value << 8) | bytes_[offset + index];

  return value;
}

void SerialCommunicationRam::Write(std::uint32_t offset, std::uint32_t width,
                                   std::uint32_t value)
{
  if ((width != 1 && width != 2 && width != 4) ||
      offset > kSiCommunicationRamSize - width ||
      (width > 1 && offset % width != 0))
    throw std::invalid_argument("SI communication RAM requires aligned 8-, 16- or 32-bit accesses.");

  for (std::uint32_t index = 0; index < width; ++index)
  {
    const auto shift = 8 * (width - index - 1);
    bytes_[offset + index] = static_cast<std::uint8_t>(value >> shift);
  }
}

std::uint32_t HollywoodClockControl::Read(std::uint32_t offset, std::uint32_t width)
{
  if (width != 4 || (offset & 3u) != 0 || offset >= kHollywoodClockSize)
    throw std::invalid_argument("Hollywood clock registers require aligned 32-bit accesses.");

  switch (offset)
  {
  case 0:
    return control_;
  case kHollywoodClockDividerOffset:
    return divider_;
  case kHollywoodClockResetOffset:
    return reset_;
  default:
    throw std::out_of_range("Unknown Hollywood clock register.");
  }
}

void HollywoodClockControl::Write(std::uint32_t offset, std::uint32_t width,
                                  std::uint32_t value)
{
  if (width != 4 || (offset & 3u) != 0 || offset >= kHollywoodClockSize)
    throw std::invalid_argument("Hollywood clock registers require aligned 32-bit accesses.");

  switch (offset)
  {
  case 0:
    control_ = value;
    return;
  case kHollywoodClockDividerOffset:
    divider_ = value;
    return;
  case kHollywoodClockResetOffset:
    reset_ = value;
    return;
  default:
    throw std::out_of_range("Unknown Hollywood clock register.");
  }
}

AddressSpace::AddressSpace() : mem1_(kMem1Size), mem2_(kMem2Size)
{
}

std::uint8_t AddressSpace::Read8(std::uint32_t address)
{
  std::vector<std::uint8_t>* memory = nullptr;
  std::size_t offset = 0;
  if (ResolveRam(address, 1, &memory, &offset))
    return (*memory)[offset];

  if (auto* device = ResolveDevice(address, 1))
    return static_cast<std::uint8_t>(device->device->Read(address - device->base, 1));

  throw std::out_of_range("Unmapped Wii read at " + FormatAddress(address) + " (8-bit).");
}

std::uint16_t AddressSpace::Read16(std::uint32_t address)
{
  RequireAligned(address, 2);
  std::vector<std::uint8_t>* memory = nullptr;
  std::size_t offset = 0;
  if (ResolveRam(address, 2, &memory, &offset))
    return ReadBigEndian16(memory->data() + offset);

  if (auto* device = ResolveDevice(address, 2))
    return static_cast<std::uint16_t>(device->device->Read(address - device->base, 2));

  throw std::out_of_range("Unmapped Wii read at " + FormatAddress(address) + " (16-bit).");
}

std::uint32_t AddressSpace::Read32(std::uint32_t address)
{
  RequireAligned(address, 4);
  std::vector<std::uint8_t>* memory = nullptr;
  std::size_t offset = 0;
  if (ResolveRam(address, 4, &memory, &offset))
    return ReadBigEndian32(memory->data() + offset);

  if (auto* device = ResolveDevice(address, 4))
    return device->device->Read(address - device->base, 4);

  throw std::out_of_range("Unmapped Wii read at " + FormatAddress(address) + " (32-bit).");
}

std::uint64_t AddressSpace::Read64(std::uint32_t address)
{
  RequireAligned(address, 8);
  return (static_cast<std::uint64_t>(Read32(address)) << 32) | Read32(address + 4);
}

void AddressSpace::Write8(std::uint32_t address, std::uint8_t value)
{
  std::vector<std::uint8_t>* memory = nullptr;
  std::size_t offset = 0;
  if (ResolveRam(address, 1, &memory, &offset))
  {
    (*memory)[offset] = value;
    return;
  }

  if (auto* device = ResolveDevice(address, 1))
  {
    device->device->Write(address - device->base, 1, value);
    return;
  }

  throw std::out_of_range("Unmapped Wii write at " + FormatAddress(address) + " (8-bit).");
}

void AddressSpace::Write16(std::uint32_t address, std::uint16_t value)
{
  RequireAligned(address, 2);
  std::vector<std::uint8_t>* memory = nullptr;
  std::size_t offset = 0;
  if (ResolveRam(address, 2, &memory, &offset))
  {
    (*memory)[offset] = static_cast<std::uint8_t>(value >> 8);
    (*memory)[offset + 1] = static_cast<std::uint8_t>(value);
    return;
  }

  if (auto* device = ResolveDevice(address, 2))
  {
    device->device->Write(address - device->base, 2, value);
    return;
  }

  throw std::out_of_range("Unmapped Wii write at " + FormatAddress(address) + " (16-bit).");
}

void AddressSpace::Write32(std::uint32_t address, std::uint32_t value)
{
  RequireAligned(address, 4);
  std::vector<std::uint8_t>* memory = nullptr;
  std::size_t offset = 0;
  if (ResolveRam(address, 4, &memory, &offset))
  {
    (*memory)[offset] = static_cast<std::uint8_t>(value >> 24);
    (*memory)[offset + 1] = static_cast<std::uint8_t>(value >> 16);
    (*memory)[offset + 2] = static_cast<std::uint8_t>(value >> 8);
    (*memory)[offset + 3] = static_cast<std::uint8_t>(value);
    return;
  }

  if (auto* device = ResolveDevice(address, 4))
  {
    device->device->Write(address - device->base, 4, value);
    return;
  }

  throw std::out_of_range("Unmapped Wii write at " + FormatAddress(address) + " (32-bit).");
}

void AddressSpace::Write64(std::uint32_t address, std::uint64_t value)
{
  RequireAligned(address, 8);
  Write32(address, static_cast<std::uint32_t>(value >> 32));
  Write32(address + 4, static_cast<std::uint32_t>(value));
}

void AddressSpace::ReadBytes(std::uint32_t address, std::uint8_t* data, std::size_t size)
{
  if (data == nullptr && size != 0)
    throw std::invalid_argument("Data pointer cannot be null for a non-empty read.");

  if (size == 0)
    return;

  if (size > std::numeric_limits<std::uint32_t>::max())
    throw std::out_of_range("Read size exceeds Wii address width.");

  std::vector<std::uint8_t>* memory = nullptr;
  std::size_t offset = 0;
  if (!ResolveRam(address, static_cast<std::uint32_t>(size), &memory, &offset))
    throw std::out_of_range("Bulk reads must target RAM.");

  std::copy(memory->begin() + static_cast<std::ptrdiff_t>(offset),
            memory->begin() + static_cast<std::ptrdiff_t>(offset + size), data);
}

void AddressSpace::WriteBytes(std::uint32_t address, const std::uint8_t* data, std::size_t size)
{
  if (data == nullptr && size != 0)
    throw std::invalid_argument("Data pointer cannot be null for a non-empty write.");

  if (size == 0)
    return;

  if (size > std::numeric_limits<std::uint32_t>::max())
    throw std::out_of_range("Write size exceeds Wii address width.");

  std::vector<std::uint8_t>* memory = nullptr;
  std::size_t offset = 0;
  if (!ResolveRam(address, static_cast<std::uint32_t>(size), &memory, &offset))
    throw std::out_of_range("Bulk writes must target RAM.");

  std::copy(data, data + size, memory->begin() + static_cast<std::ptrdiff_t>(offset));
}

void AddressSpace::MapDevice(std::uint32_t base, std::uint32_t size, MmioDevice& device)
{
  if (size == 0 || static_cast<std::uint64_t>(base) + size >
                       static_cast<std::uint64_t>(std::numeric_limits<std::uint32_t>::max()) + 1)
    throw std::invalid_argument("Invalid MMIO device range.");

  const auto end = static_cast<std::uint64_t>(base) + size;
  for (const auto& mapping : devices_)
  {
    const auto existing_end = static_cast<std::uint64_t>(mapping.base) + mapping.size;
    if (base < existing_end && mapping.base < end)
      throw std::invalid_argument("MMIO device ranges cannot overlap.");
  }

  devices_.push_back({base, size, &device});
}

VideoInterface::VideoInterface(AddressSpace& memory)
    : memory_(memory), registers_(kViRegisterSize / sizeof(std::uint16_t))
{
}

std::uint32_t VideoInterface::Read(std::uint32_t offset, std::uint32_t width)
{
  if ((width != 1 && width != 2 && width != 4) || offset % width != 0 ||
      offset > kViRegisterSize - width)
    throw std::invalid_argument("VI registers support byte reads and aligned 16- or 32-bit accesses.");

  const auto index = offset / sizeof(std::uint16_t);
  if (width == 1)
  {
    const auto value = registers_[index];
    return (offset & 1u) == 0 ? value >> 8 : value & 0xFFu;
  }

  if (width == 2)
    return registers_[index];

  return (static_cast<std::uint32_t>(registers_[index]) << 16) |
         registers_[index + 1];
}

void VideoInterface::Write(std::uint32_t offset, std::uint32_t width, std::uint32_t value)
{
  if ((width != 2 && width != 4) || offset % width != 0 ||
      offset > kViRegisterSize - width)
    throw std::invalid_argument("VI registers require aligned 16- or 32-bit accesses.");

  const auto index = offset / sizeof(std::uint16_t);
  if (width == 2)
  {
    registers_[index] = static_cast<std::uint16_t>(value);
    return;
  }

  registers_[index] = static_cast<std::uint16_t>(value >> 16);
  registers_[index + 1] = static_cast<std::uint16_t>(value);
}

VideoFrame VideoInterface::CaptureFrame() const
{
  VideoFrame frame{kVideoWidth, kVideoHeight, {}};
  if ((registers_[kViDisplayControlOffset / sizeof(std::uint16_t)] &
       kViDisplayEnabled) == 0)
    return frame;

  constexpr std::size_t bytesPerPixel = 2;
  constexpr std::size_t sourceSize =
      static_cast<std::size_t>(kVideoWidth) * kVideoHeight * bytesPerPixel;
  const auto framebufferInfo =
      (static_cast<std::uint32_t>(
           registers_[kViFramebufferInfoOffset / sizeof(std::uint16_t)])
       << 16) |
      registers_[kViFramebufferInfoOffset / sizeof(std::uint16_t) + 1];
  const auto framebufferAddress = (framebufferInfo & 0x10000000u) != 0
                                      ? (framebufferInfo & 0x00FFFFFFu) << 5
                                      : framebufferInfo & 0x00FFFFFFu;
  std::vector<std::uint8_t> yuyv(sourceSize);
  memory_.ReadBytes(framebufferAddress, yuyv.data(), yuyv.size());

  frame.rgba.resize(static_cast<std::size_t>(kVideoWidth) * kVideoHeight * 4);
  for (std::size_t source = 0, destination = 0;
       source < yuyv.size(); source += 4, destination += 8)
  {
    const int y0 = yuyv[source];
    const int u = static_cast<int>(yuyv[source + 1]) - 128;
    const int y1 = yuyv[source + 2];
    const int v = static_cast<int>(yuyv[source + 3]) - 128;

    const auto writePixel = [&](std::size_t output, int y)
    {
      const int luma = std::max(0, y - 16);
      frame.rgba[output] = ClampColor((298 * luma + 409 * v + 128) >> 8);
      frame.rgba[output + 1] = ClampColor((298 * luma - 100 * u - 208 * v + 128) >> 8);
      frame.rgba[output + 2] = ClampColor((298 * luma + 516 * u + 128) >> 8);
      frame.rgba[output + 3] = 0xFF;
    };

    writePixel(destination, y0);
    writePixel(destination + 4, y1);
  }

  return frame;
}

bool AddressSpace::ResolveRam(std::uint32_t address, std::uint32_t width,
                              std::vector<std::uint8_t>** memory, std::size_t* offset)
{
  std::uint64_t physical_address = address;
  if ((address >= 0x80000000u && address < 0x81800000u) ||
      (address >= 0xC0000000u && address < 0xC1800000u))
  {
    physical_address = address & 0x01FFFFFFu;
  }
  else if ((address >= 0x90000000u && address < 0x94000000u) ||
           (address >= 0xD0000000u && address < 0xD4000000u))
  {
    physical_address = 0x10000000u + (address & 0x03FFFFFFu);
  }

  if (physical_address < mem1_.size())
  {
    *memory = &mem1_;
    *offset = static_cast<std::size_t>(physical_address);
  }
  else if (physical_address >= 0x10000000u &&
           physical_address - 0x10000000u < mem2_.size())
  {
    *memory = &mem2_;
    *offset = static_cast<std::size_t>(physical_address - 0x10000000u);
  }
  else
  {
    return false;
  }

  return width <= (*memory)->size() - *offset;
}

AddressSpace::DeviceMapping* AddressSpace::ResolveDevice(std::uint32_t address,
                                                         std::uint32_t width)
{
  for (auto& mapping : devices_)
  {
    const auto offset = static_cast<std::uint64_t>(address) - mapping.base;
    if (address >= mapping.base && offset + width <= mapping.size)
      return &mapping;
  }

  return nullptr;
}

void AddressSpace::RequireAligned(std::uint32_t address, std::uint32_t width)
{
  if ((address & (width - 1)) != 0)
    throw std::invalid_argument("Unaligned Wii memory access.");
}

WiiRuntime::WiiRuntime() : video_(memory_)
{
  memory_.MapDevice(kPiRegisterBase, 8, processor_);
  memory_.MapDevice(kViRegisterBase, kViRegisterSize, video_);
  memory_.MapDevice(kMiRegisterBase, kMiRegisterSize, memoryInterface_);
  memory_.MapDevice(kDspControlBase, 2, dsp_);
  memory_.MapDevice(kAiRegisterBase, kAiRegisterSize, audio_);
  memory_.MapDevice(kExiRegisterBase, kExiRegisterSize, expansion_);
  memory_.MapDevice(kDiConfigBase, sizeof(std::uint32_t), discConfig_);
  memory_.MapDevice(kSiRegisterBase, kSiRegisterSize, serial_);
  memory_.MapDevice(kSiCommunicationRamBase, kSiCommunicationRamSize, serialRam_);
  memory_.MapDevice(kHollywoodClockBase, kHollywoodClockSize, hollywoodClock_);
  memory_.MapDevice(kHollywoodInterruptBase, 8, hollywoodInterrupts_);
}
}
