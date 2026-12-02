#include "wsr_wii_runtime.hpp"

#include <algorithm>
#include <limits>
#include <stdexcept>

namespace wsr::runtime
{
namespace
{
constexpr std::uint32_t kMem1Size = 24 * 1024 * 1024;
constexpr std::uint32_t kMem2Size = 64 * 1024 * 1024;
constexpr std::uint32_t kPiRegisterBase = 0xCC003000;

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

  throw std::out_of_range("Unmapped Wii address.");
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

  throw std::out_of_range("Unmapped Wii address.");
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

  throw std::out_of_range("Unmapped Wii address.");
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

  throw std::out_of_range("Unmapped Wii address.");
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

  throw std::out_of_range("Unmapped Wii address.");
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

  throw std::out_of_range("Unmapped Wii address.");
}

void AddressSpace::Write64(std::uint32_t address, std::uint64_t value)
{
  RequireAligned(address, 8);
  Write32(address, static_cast<std::uint32_t>(value >> 32));
  Write32(address + 4, static_cast<std::uint32_t>(value));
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

WiiRuntime::WiiRuntime()
{
  memory_.MapDevice(kPiRegisterBase, 8, processor_);
}
}
