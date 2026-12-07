param(
    [string]$Compiler = "clang++"
)

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
$cliProject = Join-Path $repoRoot "WSR.WiiCompiled.Recompiler.Cli\WSR.WiiCompiled.Recompiler.Cli.csproj"
$compilerCommand = Get-Command $Compiler -ErrorAction SilentlyContinue
if (-not $compilerCommand) {
    throw "C++ compiler '$Compiler' was not found. Pass its path with -Compiler."
}

$tempDir = Join-Path $env:TEMP ("wsr-paired-smoke-" + [guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Path $tempDir | Out-Null
try {
    $dolPath = Join-Path $tempDir "paired.dol"
    $cppPath = Join-Path $tempDir "paired.cpp"
    $framebufferSize = 640 * 480 * 2
    $image = New-Object byte[] (0x200 + $framebufferSize)

    function Write-Be32([byte[]]$Buffer, [int]$Offset, [uint32]$Value) {
        $bytes = [BitConverter]::GetBytes($Value)
        if ([BitConverter]::IsLittleEndian) {
            [Array]::Reverse($bytes)
        }
        [Array]::Copy($bytes, 0, $Buffer, $Offset, 4)
    }

    function Encode-SprXForm([uint32]$Target, [uint32]$Spr, [uint32]$ExtendedOpcode) {
        return [uint32]((31 -shl 26) -bor ($Target -shl 21) -bor (($Spr -band 0x1F) -shl 16) -bor (($Spr -band 0x3E0) -shl 6) -bor ($ExtendedOpcode -shl 1))
    }

    function Encode-XForm([uint32]$Target, [uint32]$First, [uint32]$Second, [uint32]$ExtendedOpcode) {
        return [uint32]((31 -shl 26) -bor ($Target -shl 21) -bor ($First -shl 16) -bor ($Second -shl 11) -bor ($ExtendedOpcode -shl 1))
    }

    Write-Be32 $image 0 0x100
    Write-Be32 $image 0x48 ([Convert]::ToUInt32("80003100", 16))
    Write-Be32 $image 0xE0 ([Convert]::ToUInt32("80003100", 16))
    Write-Be32 $image 0x1C 0x200
    Write-Be32 $image 0x64 ([Convert]::ToUInt32("80001000", 16))
    Write-Be32 $image 0xAC $framebufferSize
    $instructions = @(
        "3C60CC00",
        "60632000",
        "38800001",
        "90830000",
        "3C801000",
        "60840080",
        "9083001C",
        "E0230000",
        "1041082A",
        "F0440002",
        "E0659000",
        (Encode-SprXForm 9 914 467).ToString("X8"),
        (Encode-SprXForm 10 914 339).ToString("X8"),
        "E0862000",
        (Encode-SprXForm 11 915 467).ToString("X8"),
        "F0873000",
        (Encode-XForm 3 4 5 23).ToString("X8"),
        (Encode-XForm 6 7 8 183).ToString("X8"),
        (Encode-XForm 9 10 11 10).ToString("X8"),
        (Encode-XForm 12 13 14 11).ToString("X8"),
        ([uint32]((Encode-XForm 15 16 17 150) -bor 1)).ToString("X8"),
        (Encode-XForm 18 19 20 534).ToString("X8"),
        (Encode-XForm 12 0 7 533).ToString("X8"),
        (Encode-XForm 12 0 8 661).ToString("X8"),
        (Encode-XForm 15 9 5 597).ToString("X8"),
        (Encode-XForm 15 10 5 725).ToString("X8"),
        "FC60081E",
        "FD900080",
        "FC40048E",
        "FE80A10C",
        "FD4A3D8E",
        "FE20008C",
        "FD20004C",
        ([uint32]((Encode-XForm 3 4 5 778) -bor 1)).ToString("X8"),
        ([uint32]((Encode-XForm 6 7 8 552) -bor 1)).ToString("X8"),
        "4D657472"
    )
    Write-Be32 $image 0x90 ([uint32]($instructions.Length * 4))
    for ($index = 0; $index -lt $instructions.Length; $index++) {
        Write-Be32 $image (0x100 + 4 * $index) ([Convert]::ToUInt32($instructions[$index], 16))
    }
    for ($offset = 0x200; $offset -lt $image.Length; $offset += 4) {
        $image[$offset] = 81
        $image[$offset + 1] = 90
        $image[$offset + 2] = 145
        $image[$offset + 3] = 240
    }
    [IO.File]::WriteAllBytes($dolPath, $image)

    & dotnet run --project $cliProject -- $dolPath $cppPath --native
    if ($LASTEXITCODE -ne 0) {
        throw "The recompiler CLI failed."
    }
    if (-not (Test-Path -LiteralPath (Join-Path $tempDir "recompiled.hpp")) -or
        -not (Test-Path -LiteralPath (Join-Path $tempDir "recompiled_dispatch.cpp")) -or
        -not (Test-Path -LiteralPath (Join-Path $tempDir "recompiled_loader.cpp")) -or
        -not (Get-ChildItem -LiteralPath $tempDir -Filter "recompiled_text_*.cpp")) {
        throw "The recompiler did not emit the split native compilation units."
    }

    $nativeExecutable = Join-Path $tempDir "native-build\Release\wsr_recompiled.exe"
    $framePath = Join-Path $tempDir "frame.bmp"
    $nativeOutput = & $nativeExecutable ($instructions.Length - 1) $framePath
    if ($LASTEXITCODE -ne 0) {
        throw "The generated native executable failed."
    }
    if (-not ($nativeOutput -match "Running native preview: 35 / 35 instructions")) {
        throw "The native runner did not report instruction progress."
    }
    $nativeOutput | Write-Output
    if (-not (Test-Path -LiteralPath $framePath) -or (Get-Item -LiteralPath $framePath).Length -le 54) {
        throw "The generated native executable did not save its VI frame."
    }

    $harness = @'

#include <cstdio>

#define CHECK(expression) \
  do { \
    if (!(expression)) { \
      std::fprintf(stderr, "Failed: %s\n", #expression); \
      return __LINE__; \
    } \
  } while (false)

int main()
{
  try
  {
  wsr_recomp::State state{};
  wsr_recomp::load_image(state);
  CHECK(wsr_recomp::run(state, 7u) == 7u);
  state.pc = 0x8000311Cu;
  state.gpr[3] = 0x80000000u;
  state.gpr[4] = 0x80000000u;
  state.gpr[5] = 0x80000100u;
  state.gpr[6] = 0x80000200u;
  state.gpr[7] = 0x80000300u;
  state.gpr[9] = (5u << 16) | (1u << 24);
  state.gpr[11] = 5u | (1u << 8);
  state.runtime.Memory().Write8(0x80000000u, 64u);
  state.runtime.Memory().Write8(0x80000001u, 128u);
  state.runtime.Memory().Write8(0x80000100u, 7u);
  state.runtime.Memory().Write16(0x80000200u, 0xFFFEu);
  state.runtime.Memory().Write16(0x80000202u, 4u);

  CHECK(wsr_recomp::run(state, 3u) == 3u);
  CHECK(wsr_recomp::paired_lane(state, 1u, 0u) == 64.0f);
  CHECK(wsr_recomp::paired_lane(state, 1u, 1u) == 128.0f);
  CHECK(wsr_recomp::paired_lane(state, 2u, 0u) == 128.0f);
  CHECK(wsr_recomp::paired_lane(state, 2u, 1u) == 256.0f);
  CHECK(wsr_recomp::run(state, 1u) == 1u);
  CHECK(wsr_recomp::paired_lane(state, 3u, 0u) == 7.0f);
  CHECK(wsr_recomp::paired_lane(state, 3u, 1u) == 1.0f);
  CHECK(wsr_recomp::run(state, 2u) == 2u);
  CHECK(state.gqr[2] == state.gpr[10]);
  CHECK(wsr_recomp::run(state, 1u) == 1u);
  CHECK(wsr_recomp::paired_lane(state, 4u, 0u) == -1.0f);
  CHECK(wsr_recomp::paired_lane(state, 4u, 1u) == 2.0f);
  CHECK(wsr_recomp::run(state, 2u) == 2u);
  CHECK(state.runtime.Memory().Read8(0x80000002u) == 128u);
  CHECK(state.runtime.Memory().Read8(0x80000003u) == 255u);
  CHECK(state.runtime.Memory().Read16(0x80000300u) == 0xFFFEu);
  CHECK(state.runtime.Memory().Read16(0x80000302u) == 4u);
  CHECK(wsr_recomp::run(state, 6u) == 6u);
  state.gpr[7] = 0x80000400u;
  state.gpr[8] = 0x80000500u;
  state.gpr[9] = 0x80000600u;
  state.gpr[10] = 0x80000700u;
  state.xer = 5u;
  const std::uint8_t indexed_bytes[] = {0x11u, 0x22u, 0x33u, 0x44u, 0x55u};
  const std::uint8_t immediate_bytes[] = {0xA1u, 0xB2u, 0xC3u, 0xD4u, 0xE5u};
  state.runtime.Memory().WriteBytes(0x80000400u, indexed_bytes, sizeof(indexed_bytes));
  state.runtime.Memory().WriteBytes(0x80000600u, immediate_bytes, sizeof(immediate_bytes));
  CHECK(wsr_recomp::run(state, 2u) == 2u);
  CHECK(state.gpr[12] == 0x11223344u && state.gpr[13] == 0x55000000u);
  for (std::uint32_t index = 0; index < sizeof(indexed_bytes); ++index)
    CHECK(state.runtime.Memory().Read8(0x80000500u + index) == indexed_bytes[index]);
  CHECK(wsr_recomp::run(state, 2u) == 2u);
  CHECK(state.gpr[15] == 0xA1B2C3D4u && state.gpr[16] == 0xE5000000u);
  for (std::uint32_t index = 0; index < sizeof(immediate_bytes); ++index)
    CHECK(state.runtime.Memory().Read8(0x80000700u + index) == immediate_bytes[index]);
  state.fpr[1] = -3.75;
  CHECK(wsr_recomp::run(state, 1u) == 1u);
  CHECK(state.fpr[3].bits == 0xFFF80000FFFFFFFDull);
  state.fpscr = 0x8000E000u;
  CHECK(wsr_recomp::run(state, 1u) == 1u);
  CHECK(((state.cr >> 16) & 0xFu) == 0xEu);
  CHECK(wsr_recomp::run(state, 1u) == 1u);
  CHECK(state.fpr[2].bits == 0xFFF800008000E000ull);
  CHECK(wsr_recomp::run(state, 1u) == 1u);
  CHECK(state.fpscr == 0xA000E200u);
  state.fpr[7].bits = 0xD050A00Bu;
  CHECK(wsr_recomp::run(state, 1u) == 1u);
  CHECK(state.fpscr == 0xB050E00Bu);
  CHECK(wsr_recomp::run(state, 1u) == 1u);
  CHECK(state.fpscr == 0xB050A00Bu);
  CHECK(wsr_recomp::run(state, 1u) == 1u);
  CHECK(state.fpscr == 0xB050A00Bu);
  state.pc = 0x80003184u;
  state.gpr[4] = 0x7FFFFFFFu;
  state.gpr[5] = 1u;
  CHECK(wsr_recomp::run(state, 1u) == 1u);
  CHECK(state.gpr[3] == 0x80000000u);
  CHECK((state.xer & 0xC0000000u) == 0xC0000000u);
  CHECK(((state.cr >> 28) & 0xFu) == 9u);
  state.gpr[7] = 1u;
  state.gpr[8] = 0x80000000u;
  CHECK(wsr_recomp::run(state, 1u) == 1u);
  CHECK(state.gpr[6] == 0x7FFFFFFFu);
  CHECK((state.xer & 0xC0000000u) == 0xC0000000u);
  CHECK(((state.cr >> 28) & 0xFu) == 5u);
  state.pc = 0x8000318Cu;
  bool unsupportedInstructionTrapped = false;
  try
  {
    wsr_recomp::run(state, 1u);
  }
  catch (const std::runtime_error& exception)
  {
    unsupportedInstructionTrapped =
        std::string(exception.what()).find("0x4D657472") != std::string::npos &&
        std::string(exception.what()).find("PowerPC PC 0x8000318C") != std::string::npos;
  }
  CHECK(unsupportedInstructionTrapped);
  const auto frame = state.runtime.Video().CaptureFrame();
  CHECK(frame.rgba.size() == 640u * 480u * 4u);
  CHECK(frame.rgba[0] > 240u && frame.rgba[1] < 16u && frame.rgba[2] < 16u);
  return 0;
  }
  catch (const std::exception& exception)
  {
    std::fprintf(stderr, "Native runtime exception: %s\n", exception.what());
    return 100;
  }
}
'@
    [IO.File]::AppendAllText($cppPath, $harness, [Text.UTF8Encoding]::new($false))

    $executablePath = Join-Path $tempDir "paired-smoke.exe"
    & $compilerCommand.Source -std=c++17 -Wall -Werror -I $tempDir $cppPath `
        (Join-Path $tempDir "wsr_wii_runtime.cpp") -o $executablePath
    if ($LASTEXITCODE -ne 0) {
        throw "The generated C++ failed to compile."
    }

    & $executablePath
    if ($LASTEXITCODE -ne 0) {
        throw "The generated paired-single checks failed at harness line $LASTEXITCODE."
    }

    Write-Output "Native launch, VI frame capture, unsupported-instruction trap, PPC overflow arithmetic, string transfers, FPSCR controls, integer conversion, paired-single, W=1, GQR SPR, and quantization smoke tests passed."
}
finally {
    if (Test-Path -LiteralPath $tempDir) {
        Remove-Item -LiteralPath $tempDir -Recurse -Force
    }
}
