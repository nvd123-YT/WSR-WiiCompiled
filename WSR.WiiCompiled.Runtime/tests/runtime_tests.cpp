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

  auto& hollywoodInterrupts = runtime.HollywoodInterrupts();
  hollywoodInterrupts.Raise(0x40000000);
  assert(!runtime.InterruptPending());
  memory.Write32(0xCD000034, 0x40000000);
  assert(runtime.InterruptPending());
  assert(memory.Read32(0xCD000034) == 0x40000000);
  memory.Write32(0xCD000030, 0x40000000);
  assert(!runtime.InterruptPending());

  auto& memoryInterface = runtime.MemoryInterfaceRegisters();
  memoryInterface.Raise(0x10);
  assert(!runtime.InterruptPending());
  memory.Write16(0xCC00401C, 0x10);
  assert(runtime.InterruptPending());
  assert(memory.Read16(0xCC00401C) == 0x10);
  memory.Write16(0xCC00401E, 0x10);
  assert(!runtime.InterruptPending());
  memory.Write16(0xCC004000, 0x1234);
  assert(memory.Read16(0xCC004000) == 0x1234);

  auto& dsp = runtime.Dsp();
  memory.Write16(0xCC00500A, 0x0150);
  assert(memory.Read16(0xCC00500A) == 0x0150);
  dsp.Raise(0x0080);
  memory.Write16(0xCC00500A, 0x0100);
  assert(runtime.InterruptPending());
  memory.Write16(0xCC00500A, 0x0180);
  assert(!runtime.InterruptPending());
  assert(memory.Read16(0xCC00500A) == 0x0100);

  auto& audio = runtime.Audio();
  audio.RaiseInterrupt();
  memory.Write32(0xCD006C00, 1u << 2);
  assert(runtime.InterruptPending());
  memory.Write32(0xCD006C00, (1u << 2) | (1u << 3));
  assert(!runtime.InterruptPending());
  assert(memory.Read32(0xCD006C00) == (1u << 2));

  auto& expansion = runtime.Expansion();
  expansion.Raise(0, 1u << 1);
  memory.Write32(0xCD006800, 1u << 0);
  assert(runtime.InterruptPending());
  memory.Write32(0xCD006800, (1u << 0) | (1u << 1));
  assert(!runtime.InterruptPending());
  assert(memory.Read32(0xCD006800) == (1u << 0));
  memory.Write32(0xCD006814, 1u << 2);
  assert(memory.Read32(0xCD006814) == (1u << 2));
  memory.Write32(0xCD006800, (1u << 0) | (1u << 2));
  memory.Write32(0xCD00680C, 1u);
  assert(memory.Read32(0xCD00680C) == 0);
  assert(runtime.InterruptPending());
  memory.Write32(0xCD006800, 1u << 3);
  assert(!runtime.InterruptPending());

  assert(memory.Read32(0xCD006024) == 0);
  memory.Write32(0xCD006024, 0x1234);
  assert(memory.Read32(0xCD006024) == 0x1234);

  memory.Write32(0xCD006430, 0x01234567);
  assert(memory.Read32(0xCD006430) == 0x01234567);
  memory.Write32(0xCD006434, 1u << 30);
  assert(!runtime.InterruptPending());
  memory.Write32(0xCD006434, (1u << 30) | 1u);
  assert(runtime.InterruptPending());
  assert(memory.Read32(0xCD006434) == ((1u << 31) | (1u << 30)));
  memory.Write32(0xCD006434, (1u << 30) | (1u << 31));
  assert(!runtime.InterruptPending());
  assert(memory.Read32(0xCD006434) == (1u << 30));
  memory.Write32(0xCD006438, 0xFFFFFFFFu);
  assert(memory.Read32(0xCD006438) == 0);
  memory.Write32(0xCD006480, 0x12345678);
  assert(memory.Read32(0xCD006480) == 0x12345678);
  assert(memory.Read8(0xCD006481) == 0x34);
  memory.Write16(0xCD006484, 0xABCD);
  assert(memory.Read32(0xCD006484) == 0xABCD0000);

  memory.Write32(0xCD800180, 0x100);
  assert(memory.Read32(0xCD800180) == 0x100);
  memory.Write32(0xCD8001CC, 0x04640FC0);
  assert(memory.Read32(0xCD8001CC) == 0x04640FC0);
  memory.Write32(0xCD8001D0, 0xC0000000);
  assert(memory.Read32(0xCD8001D0) == 0xC0000000);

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
