#include "wsr_wii_runtime.hpp"

#include <cassert>
#include <stdexcept>
#include <string>
#include <vector>

int main()
{
  wsr::runtime::WiiRuntime runtime;
  auto& memory = runtime.Memory();

  memory.Write32(0x80000000, 0x12345678);
  assert(memory.Read32(0x00000000) == 0x12345678);
  assert(memory.Read16(0xC0000000) == 0x1234);

  memory.Write32(0x90000000, 0xAABBCCDD);
  assert(memory.Read32(0xD0000000) == 0xAABBCCDD);

  memory.Write64(0x80000008, 0x0123456789ABCDEF);
  assert(memory.Read64(0xC0000008) == 0x0123456789ABCDEF);

  std::vector<std::uint8_t> xfb(640u * 480u * 2u);
  for (std::size_t offset = 0; offset < xfb.size(); offset += 4)
  {
    xfb[offset] = 235;
    xfb[offset + 1] = 128;
    xfb[offset + 2] = 235;
    xfb[offset + 3] = 128;
  }
  for (std::size_t offset = 4; offset < xfb.size(); offset += 4)
  {
    xfb[offset] = 16;
    xfb[offset + 2] = 16;
  }
  memory.WriteBytes(0x80100000, xfb.data(), xfb.size());
  memory.Write16(0xCC002002, 1);
  memory.Write32(0xCC00201C, 0x10008000);
  assert(memory.Read32(0xCC00201C) == 0x10008000);
  assert(memory.Read8(0xCC00201C) == 0x10);
  assert(memory.Read8(0xCC00201D) == 0);
  const auto frame = runtime.Video().CaptureFrame();
  assert(frame.width == 640 && frame.height == 480);
  assert(frame.rgba.size() == 640u * 480u * 4u);
  assert(frame.rgba[0] == 255 && frame.rgba[1] == 255 && frame.rgba[2] == 255);
  assert(frame.rgba[3] == 255);
  assert(frame.rgba[8] == 0 && frame.rgba[9] == 0 && frame.rgba[10] == 0);
  memory.Write16(0xCC002002, 0);
  assert(runtime.Video().CaptureFrame().rgba.empty());

  auto& processor = runtime.Processor();
  processor.Raise(0x4);
  assert(!runtime.InterruptPending());
  memory.Write32(0xCC003004, 0x4);
  assert(runtime.InterruptPending());
  memory.Write32(0xCC003000, 0x4);
  assert(!runtime.InterruptPending());

  bool threw = false;
  try
  {
    memory.Read32(0x80000001);
  }
  catch (const std::invalid_argument&)
  {
    threw = true;
  }
  assert(threw);

  bool unmappedAddressReported = false;
  try
  {
    memory.Read32(0xCC006000);
  }
  catch (const std::out_of_range& exception)
  {
    unmappedAddressReported =
        std::string(exception.what()).find("0xCC006000") != std::string::npos;
  }
  assert(unmappedAddressReported);
}
