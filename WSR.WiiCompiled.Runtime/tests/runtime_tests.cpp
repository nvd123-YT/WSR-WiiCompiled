#include "wsr_wii_runtime.hpp"

#include <cassert>
#include <stdexcept>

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
}
