#pragma once

#include <cstddef>
#include <cstdint>
#include <vector>

namespace wsr::runtime
{
class MmioDevice
{
public:
  virtual ~MmioDevice() = default;
  virtual std::uint32_t Read(std::uint32_t offset, std::uint32_t width) = 0;
  virtual void Write(std::uint32_t offset, std::uint32_t width, std::uint32_t value) = 0;
};

class ProcessorInterface final : public MmioDevice
{
public:
  std::uint32_t Read(std::uint32_t offset, std::uint32_t width) override;
  void Write(std::uint32_t offset, std::uint32_t width, std::uint32_t value) override;
  void Raise(std::uint32_t causes);
  bool InterruptPending() const;

private:
  std::uint32_t causes_{};
  std::uint32_t mask_{};
};

class HollywoodInterruptController final : public MmioDevice
{
public:
  std::uint32_t Read(std::uint32_t offset, std::uint32_t width) override;
  void Write(std::uint32_t offset, std::uint32_t width, std::uint32_t value) override;
  void Raise(std::uint32_t causes);
  bool InterruptPending() const;

private:
  std::uint32_t causes_{};
  std::uint32_t mask_{};
};

class MemoryInterface final : public MmioDevice
{
public:
  std::uint32_t Read(std::uint32_t offset, std::uint32_t width) override;
  void Write(std::uint32_t offset, std::uint32_t width, std::uint32_t value) override;
  void Raise(std::uint16_t causes);
  bool InterruptPending() const;

private:
  std::uint16_t registers_[22]{};
};

class DspControl final : public MmioDevice
{
public:
  std::uint32_t Read(std::uint32_t offset, std::uint32_t width) override;
  void Write(std::uint32_t offset, std::uint32_t width, std::uint32_t value) override;
  void Raise(std::uint16_t causes);
  bool InterruptPending() const;

private:
  std::uint16_t control_{};
};

class AudioInterface final : public MmioDevice
{
public:
  std::uint32_t Read(std::uint32_t offset, std::uint32_t width) override;
  void Write(std::uint32_t offset, std::uint32_t width, std::uint32_t value) override;
  void RaiseInterrupt();
  bool InterruptPending() const;

private:
  std::uint32_t registers_[8]{};
};

class ExpansionInterface final : public MmioDevice
{
public:
  std::uint32_t Read(std::uint32_t offset, std::uint32_t width) override;
  void Write(std::uint32_t offset, std::uint32_t width, std::uint32_t value) override;
  void Raise(std::uint32_t channel, std::uint32_t causes);
  bool InterruptPending() const;

private:
  std::uint32_t registers_[15]{};
};

class DiscInterfaceConfig final : public MmioDevice
{
public:
  std::uint32_t Read(std::uint32_t offset, std::uint32_t width) override;
  void Write(std::uint32_t offset, std::uint32_t width, std::uint32_t value) override;

private:
  std::uint32_t value_{};
};

class SerialInterface final : public MmioDevice
{
public:
  std::uint32_t Read(std::uint32_t offset, std::uint32_t width) override;
  void Write(std::uint32_t offset, std::uint32_t width, std::uint32_t value) override;
  bool InterruptPending() const;

private:
  std::uint32_t registers_[16]{};
};

class SerialCommunicationRam final : public MmioDevice
{
public:
  std::uint32_t Read(std::uint32_t offset, std::uint32_t width) override;
  void Write(std::uint32_t offset, std::uint32_t width, std::uint32_t value) override;

private:
  std::uint8_t bytes_[128]{};
};

class HollywoodClockControl final : public MmioDevice
{
public:
  std::uint32_t Read(std::uint32_t offset, std::uint32_t width) override;
  void Write(std::uint32_t offset, std::uint32_t width, std::uint32_t value) override;

private:
  std::uint32_t control_{};
  std::uint32_t divider_{};
  std::uint32_t reset_{};
};

class AddressSpace
{
public:
  AddressSpace();

  std::uint8_t Read8(std::uint32_t address);
  std::uint16_t Read16(std::uint32_t address);
  std::uint32_t Read32(std::uint32_t address);
  std::uint64_t Read64(std::uint32_t address);
  void Write8(std::uint32_t address, std::uint8_t value);
  void Write16(std::uint32_t address, std::uint16_t value);
  void Write32(std::uint32_t address, std::uint32_t value);
  void Write64(std::uint32_t address, std::uint64_t value);
  void ReadBytes(std::uint32_t address, std::uint8_t* data, std::size_t size);
  void WriteBytes(std::uint32_t address, const std::uint8_t* data, std::size_t size);
  void MapDevice(std::uint32_t base, std::uint32_t size, MmioDevice& device);

private:
  struct DeviceMapping
  {
    std::uint32_t base;
    std::uint32_t size;
    MmioDevice* device;
  };

  bool ResolveRam(std::uint32_t address, std::uint32_t width,
                  std::vector<std::uint8_t>** memory, std::size_t* offset);
  DeviceMapping* ResolveDevice(std::uint32_t address, std::uint32_t width);
  static void RequireAligned(std::uint32_t address, std::uint32_t width);

  std::vector<std::uint8_t> mem1_;
  std::vector<std::uint8_t> mem2_;
  std::vector<DeviceMapping> devices_;
};

struct VideoFrame
{
  std::uint32_t width{};
  std::uint32_t height{};
  std::vector<std::uint8_t> rgba;
};

class VideoInterface final : public MmioDevice
{
public:
  explicit VideoInterface(AddressSpace& memory);

  std::uint32_t Read(std::uint32_t offset, std::uint32_t width) override;
  void Write(std::uint32_t offset, std::uint32_t width, std::uint32_t value) override;
  VideoFrame CaptureFrame() const;

private:
  AddressSpace& memory_;
  std::vector<std::uint16_t> registers_;
};

class WiiRuntime
{
public:
  WiiRuntime();

  AddressSpace& Memory() { return memory_; }
  ProcessorInterface& Processor() { return processor_; }
  HollywoodInterruptController& HollywoodInterrupts() { return hollywoodInterrupts_; }
  MemoryInterface& MemoryInterfaceRegisters() { return memoryInterface_; }
  DspControl& Dsp() { return dsp_; }
  AudioInterface& Audio() { return audio_; }
  ExpansionInterface& Expansion() { return expansion_; }
  DiscInterfaceConfig& DiscConfig() { return discConfig_; }
  SerialInterface& Serial() { return serial_; }
  SerialCommunicationRam& SerialRam() { return serialRam_; }
  HollywoodClockControl& HollywoodClock() { return hollywoodClock_; }
  VideoInterface& Video() { return video_; }
  bool InterruptPending() const
  {
    return processor_.InterruptPending() || hollywoodInterrupts_.InterruptPending() ||
           memoryInterface_.InterruptPending() || dsp_.InterruptPending() ||
           audio_.InterruptPending() || expansion_.InterruptPending() ||
           serial_.InterruptPending();
  }

private:
  AddressSpace memory_;
  ProcessorInterface processor_;
  HollywoodInterruptController hollywoodInterrupts_;
  MemoryInterface memoryInterface_;
  DspControl dsp_;
  AudioInterface audio_;
  ExpansionInterface expansion_;
  DiscInterfaceConfig discConfig_;
  SerialInterface serial_;
  SerialCommunicationRam serialRam_;
  HollywoodClockControl hollywoodClock_;
  VideoInterface video_;
};
}
