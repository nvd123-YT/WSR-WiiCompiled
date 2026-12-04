using System.Buffers.Binary;
using WSR.WiiCompiled.Recompiler;
using Xunit;

namespace WSR.WiiCompiled.Tests;

public sealed class PowerPcCppRecompilerTests
{
    [Fact]
    public void DolParserLoadsTextAndDataSectionsAndEntryPoint()
    {
        var image = CreateDol(
            textAddress: 0x80003100,
            textInstruction: 0x38600001,
            dataAddress: 0x80004000,
            entryPoint: 0x80003100);

        var dol = DolExecutable.Parse(image);

        Assert.Equal(0x80003100u, dol.EntryPoint);
        Assert.Equal(2, dol.Sections.Count);
        Assert.True(dol.Sections[0].IsExecutable);
        Assert.False(dol.Sections[1].IsExecutable);
        Assert.Equal(0x38600001u, BinaryPrimitives.ReadUInt32BigEndian(dol.Sections[0].Contents.Span));
    }

    [Fact]
    public void RecompilerEmitsNativeCodeForSupportedAddiAndBranchInstructions()
    {
        var image = CreateDol(
            textAddress: 0x80003100,
            textInstruction: 0x38600001,
            dataAddress: 0,
            entryPoint: 0x80003100,
            secondTextInstruction: 0x48000009);

        var output = new PowerPcCppRecompiler().Compile(DolExecutable.Parse(image));

        Assert.Contains("state.gpr[3] = 0u + 0x00000001u", output);
        Assert.Contains("state.pc = 0x8000310Cu;", output);
        Assert.Contains("state.lr = 0x80003108u;", output);
    }

    [Fact]
    public void RecompilerReportsTranslationProgress()
    {
        var image = CreateDolWithInstructions(0x80003100, 0x38600001, 0x38800002);
        var progress = new List<string>();

        new PowerPcCppRecompiler().Compile(
            DolExecutable.Parse(image),
            progress.Add);

        Assert.Contains(progress, message => message.Contains("0/2 instructions (0%)"));
        Assert.Contains("Translated 2/2 instructions (100%)", progress);
    }

    [Fact]
    public void RecompilerDefersUnsupportedInstructionsUntilExecution()
    {
        var image = CreateDol(
            textAddress: 0x80003100,
            textInstruction: 0x7C0007FE,
            dataAddress: 0,
            entryPoint: 0x80003100);

        var output = new PowerPcCppRecompiler().Compile(DolExecutable.Parse(image));

        Assert.Contains(
            "throw std::runtime_error(\"Unsupported PowerPC instruction 0x7C0007FE at 0x80003100\")",
            output);
    }

    [Fact]
    public void RecompilerEmitsConditionalAndLinkRegisterBranches()
    {
        var image = CreateDol(
            textAddress: 0x80003100,
            textInstruction: 0x41820008,
            dataAddress: 0,
            entryPoint: 0x80003100,
            secondTextInstruction: 0x4E800020);

        var output = new PowerPcCppRecompiler().Compile(DolExecutable.Parse(image));

        Assert.Contains("branch_condition(state, 12u, 2u)", output);
        Assert.Contains("state.pc = 0x80003108u", output);
        Assert.Contains("const std::uint32_t target = state.lr & ~3u", output);
    }

    [Fact]
    public void RecompilerUsesGeneralRegisterZeroForCompareInstructions()
    {
        var image = CreateDol(
            textAddress: 0x80003100,
            textInstruction: 0x2F80FFFF,
            dataAddress: 0,
            entryPoint: 0x80003100);

        var output = new PowerPcCppRecompiler().Compile(DolExecutable.Parse(image));

        Assert.Contains("static_cast<std::int32_t>(state.gpr[0])", output);
    }

    [Fact]
    public void RecompilerUsesCorrectRegisterOperandsForAddAndSubtract()
    {
        var add = EncodeXForm(3, 4, 5, 266);
        var subf = EncodeXForm(6, 7, 8, 40);
        var image = CreateDol(
            textAddress: 0x80003100,
            textInstruction: add,
            dataAddress: 0,
            entryPoint: 0x80003100,
            secondTextInstruction: subf);

        var output = new PowerPcCppRecompiler().Compile(DolExecutable.Parse(image));

        Assert.Contains("state.gpr[3] = state.gpr[4] + state.gpr[5]", output);
        Assert.Contains("state.gpr[6] = state.gpr[8] - state.gpr[7]", output);
    }

    [Fact]
    public void RecompilerTracksCarryForImmediateArithmetic()
    {
        var addic = (12u << 26) | (3u << 21) | (4u << 16) | 1u;
        var subfic = (8u << 26) | (5u << 21) | (6u << 16) | 2u;
        var image = CreateDol(
            textAddress: 0x80003100,
            textInstruction: addic,
            dataAddress: 0,
            entryPoint: 0x80003100,
            secondTextInstruction: subfic);

        var output = new PowerPcCppRecompiler().Compile(DolExecutable.Parse(image));

        Assert.Contains("state.gpr[3] = add_with_carry(state, state.gpr[4], 0x00000001u)", output);
        Assert.Contains("state.gpr[5] = subtract_with_carry(state, 0x00000002u, state.gpr[6])", output);
    }

    [Fact]
    public void RecompilerTracksOverflowForArithmeticInstructions()
    {
        var addo = EncodeXForm(3, 4, 5, 778) | 1u;
        var addco = EncodeXForm(6, 7, 8, 522);
        var subfo = EncodeXForm(9, 10, 11, 552);
        var mullwo = EncodeXForm(12, 13, 14, 747);
        var nego = EncodeXForm(15, 16, 0, 616);
        var output = new PowerPcCppRecompiler().Compile(
            DolExecutable.Parse(CreateDolWithInstructions(
                0x80003100,
                addo,
                addco,
                subfo,
                mullwo,
                nego)));

        Assert.Contains("void update_xer_overflow(State& state, bool overflow)", output);
        Assert.Contains("add_with_overflow(state, state.gpr[4], state.gpr[5], 0u, false)", output);
        Assert.Contains("add_with_overflow(state, state.gpr[7], state.gpr[8], 0u, true)", output);
        Assert.Contains("subtract_with_overflow(state, state.gpr[11], state.gpr[10], false)", output);
        Assert.Contains("multiply_with_overflow(state, state.gpr[13], state.gpr[14])", output);
        Assert.Contains("negate_with_overflow(state, state.gpr[16])", output);
        Assert.Contains("result < std::numeric_limits<std::int32_t>::min()", output);
    }

    [Fact]
    public void RecompilerTranslatesFloatingPointLoadsStoresAndArithmetic()
    {
        var faddsF1F2F3 = 0xEC22182Au;
        var stfsF1AtR4 = 0xD0240000u;
        var image = CreateDol(
            textAddress: 0x80003100,
            textInstruction: faddsF1F2F3,
            dataAddress: 0,
            entryPoint: 0x80003100,
            secondTextInstruction: stfsF1AtR4);

        var output = new PowerPcCppRecompiler().Compile(DolExecutable.Parse(image));

        Assert.Contains("std::array<Fpr, 32> fpr{}", output);
        Assert.Contains("state.fpr[1] = static_cast<double>(static_cast<float>", output);
        Assert.Contains("state.runtime.Memory().Write32(effective_address, float_to_bits", output);
    }

    [Fact]
    public void RecompilerTranslatesPairedSingleArithmeticAndQuantizedLoadsStores()
    {
        var psAdd = EncodePairedAForm(target: 2, first: 1, second: 1, third: 0, extendedOpcode: 21);
        var psqLoad = EncodePsqDForm(opcode: 56, target: 3, baseRegister: 4, single: false, quantizationRegister: 0, displacement: 0);
        var psqStore = EncodePsqDForm(opcode: 60, target: 2, baseRegister: 4, single: true, quantizationRegister: 3, displacement: 4);
        var image = CreateDolWithInstructions(0x80003100, psAdd, psqLoad, psqStore);

        var output = new PowerPcCppRecompiler().Compile(DolExecutable.Parse(image));

        Assert.Contains("set_paired(state, 2u, paired_result0, paired_result1)", output);
        Assert.Contains("state.gqr[0u]", output);
        Assert.Contains("dequantize_value", output);
        Assert.Contains("quantize_store", output);
    }

    [Fact]
    public void RecompilerTranslatesIndexedPairedQuantizedUpdatesAndGqrSprAccess()
    {
        var psqLoadUpdate = EncodePsqXForm(target: 3, baseRegister: 4, indexRegister: 5, single: false, quantizationRegister: 2, load: true, update: true);
        var mfsprGqr2 = EncodeSprXForm(target: 6, spr: 914, extendedOpcode: 339);
        var image = CreateDolWithInstructions(0x80003100, psqLoadUpdate, mfsprGqr2);

        var output = new PowerPcCppRecompiler().Compile(DolExecutable.Parse(image));

        Assert.Contains("state.gpr[4] + state.gpr[5]", output);
        Assert.Contains("state.gpr[4] = effective_address", output);
        Assert.Contains("state.gpr[6] = state.gqr[2u]", output);
    }

    [Fact]
    public void RecompilerTranslatesSpecialRegisterAndConditionRegisterMoves()
    {
        var mflrR3 = EncodeSprXForm(target: 3, spr: 8, extendedOpcode: 339);
        var mfcrR5 = EncodeXForm(target: 5, first: 0, second: 0, extendedOpcode: 19);
        var image = CreateDol(
            textAddress: 0x80003100,
            textInstruction: mflrR3,
            dataAddress: 0,
            entryPoint: 0x80003100,
            secondTextInstruction: mfcrR5);

        var output = new PowerPcCppRecompiler().Compile(DolExecutable.Parse(image));

        Assert.Contains("state.gpr[3] = state.lr", output);
        Assert.Contains("state.gpr[5] = state.cr", output);
    }

    [Fact]
    public void RecompilerRoutesWordLoadsAndStoresThroughWiiRuntime()
    {
        var image = CreateDol(
            textAddress: 0x80003100,
            textInstruction: 0x80640004,
            dataAddress: 0,
            entryPoint: 0x80003100,
            secondTextInstruction: 0x90640000);

        var output = new PowerPcCppRecompiler().Compile(DolExecutable.Parse(image));

        Assert.Contains("#include \"wsr_wii_runtime.hpp\"", output);
        Assert.Contains("state.runtime.Memory().Read32(effective_address)", output);
        Assert.Contains("state.runtime.Memory().Write32(effective_address", output);
        Assert.Contains("void load_image(State& state)", output);
    }

    [Fact]
    public void RecompilerTranslatesIndexedMemoryAndAdditionalIntegerInstructions()
    {
        var image = CreateDolWithInstructions(
            0x80003100,
            EncodeXForm(3, 4, 5, 23),
            EncodeXForm(6, 7, 8, 183),
            EncodeXForm(9, 10, 11, 10),
            EncodeXForm(12, 13, 14, 11),
            EncodeXForm(15, 16, 17, 150) | 1u,
            EncodeXForm(18, 19, 20, 534));

        var output = new PowerPcCppRecompiler().Compile(DolExecutable.Parse(image));

        Assert.Contains("state.gpr[4] + state.gpr[5]", output);
        Assert.Contains("state.gpr[7] = effective_address", output);
        Assert.Contains("add_with_carry(state, state.gpr[10], state.gpr[11])", output);
        Assert.Contains("static_cast<std::uint64_t>(state.gpr[13]) * state.gpr[14]", output);
        Assert.Contains("state.reservation_valid = false", output);
        Assert.Contains("const std::uint32_t value = state.runtime.Memory().Read32(effective_address)", output);
    }

    [Fact]
    public void RecompilerTranslatesGenericSprAndSegmentRegisterMoves()
    {
        var image = CreateDolWithInstructions(
            0x80003100,
            EncodeSprXForm(3, 1008, 339),
            EncodeSprXForm(4, 1008, 467),
            EncodeXForm(5, 6, 0, 595),
            EncodeXForm(7, 0, 8, 242));

        var output = new PowerPcCppRecompiler().Compile(DolExecutable.Parse(image));

        Assert.Contains("state.gpr[3] = state.spr[1008u]", output);
        Assert.Contains("state.spr[1008u] = state.gpr[4]", output);
        Assert.Contains("state.gpr[5] = state.segment_registers[6u]", output);
        Assert.Contains("state.segment_registers[state.gpr[8] >> 28] = state.gpr[7]", output);
    }

    [Fact]
    public void RecompilerTranslatesPowerPcStringLoadAndStoreInstructions()
    {
        var image = CreateDolWithInstructions(
            0x80003100,
            EncodeXForm(3, 4, 5, 533),
            EncodeXForm(6, 7, 3, 597),
            EncodeXForm(8, 9, 0, 661),
            EncodeXForm(10, 11, 0, 725));

        var output = new PowerPcCppRecompiler().Compile(DolExecutable.Parse(image));

        Assert.Contains("load_string(state, effective_address, 3u, (state.xer & 0x7Fu))", output);
        Assert.Contains("load_string(state, effective_address, 6u, 3u)", output);
        Assert.Contains("store_string(state, effective_address, 8u, (state.xer & 0x7Fu))", output);
        Assert.Contains("store_string(state, effective_address, 10u, 32u)", output);
    }

    [Fact]
    public void RecompilerEmitsSignedAndUnsignedTrapComparisons()
    {
        var twi = (3u << 26) | (16u << 21) | (3u << 16) | 0xFFFFu;
        var tw = EncodeXForm(16, 4, 5, 4);
        var output = new PowerPcCppRecompiler().Compile(
            DolExecutable.Parse(CreateDolWithInstructions(0x80003100, twi, tw)));

        Assert.Contains("trap_condition(16u, state.gpr[3], 0xFFFFFFFFu, 0xFFFFu)", output);
        Assert.Contains("trap_condition(16u, state.gpr[4], state.gpr[5], state.gpr[5])", output);
        Assert.Contains("PowerPC trap exception at 0x80003100", output);
    }

    [Fact]
    public void RecompilerTranslatesFloatingPointToIntegerWordConversions()
    {
        var fctiw = (63u << 26) | (2u << 21) | (1u << 11) | (14u << 1);
        var fctiwz = (63u << 26) | (3u << 21) | (1u << 11) | (15u << 1);
        var output = new PowerPcCppRecompiler().Compile(
            DolExecutable.Parse(CreateDolWithInstructions(0x80003100, fctiw, fctiwz)));

        Assert.Contains("convert_to_integer_word(state, 2u, state.fpr[1], false)", output);
        Assert.Contains("convert_to_integer_word(state, 3u, state.fpr[1], true)", output);
        Assert.Contains("std::nearbyint(value)", output);
        Assert.Contains("std::trunc(value)", output);
    }

    [Fact]
    public void RecompilerTranslatesFloatingPointStatusAndControlInstructions()
    {
        var mcrfs = (63u << 26) | (3u << 23) | (4u << 18) | (64u << 1);
        var mffs = (63u << 26) | (2u << 21) | (583u << 1);
        var mtfsfi = (63u << 26) | (5u << 23) | (0xAu << 12) | (134u << 1);
        var mtfsf = (63u << 26) | (0xA5u << 17) | (7u << 11) | (711u << 1);
        var mtfsb0 = (63u << 26) | (17u << 21) | (70u << 1);
        var mtfsb1 = (63u << 26) | (9u << 21) | (38u << 1);
        var output = new PowerPcCppRecompiler().Compile(
            DolExecutable.Parse(CreateDolWithInstructions(
                0x80003100,
                mcrfs,
                mffs,
                mtfsfi,
                mtfsf,
                mtfsb0,
                mtfsb1)));

        Assert.Contains("const std::uint32_t fpflags", output);
        Assert.Contains("state.fpr[2].bits = 0xFFF8000000000000ull | state.fpscr", output);
        Assert.Contains("state.fpscr = ((state.fpscr & ~mask)", output);
        Assert.Contains("state.fpscr &= ~(0x80000000u >> 17u)", output);
        Assert.Contains("state.fpscr |= (0x80000000u >> 9u)", output);
        Assert.Contains("update_fpscr_summary(state)", output);
    }

    [Fact]
    public void DolParserRejectsSectionsThatExtendBeyondTheImage()
    {
        var image = new byte[0x104];
        WriteHeaderUInt32(image, 0x00, 0x100);
        WriteHeaderUInt32(image, 0x48, 0x80003100);
        WriteHeaderUInt32(image, 0x90, 8);

        Assert.Throws<InvalidDataException>(() => DolExecutable.Parse(image));
    }

    private static byte[] CreateDol(
        uint textAddress,
        uint textInstruction,
        uint dataAddress,
        uint entryPoint,
        uint? secondTextInstruction = null)
    {
        var textSize = secondTextInstruction.HasValue ? 8u : 4u;
        var dataSize = dataAddress == 0 ? 0u : 4u;
        var image = new byte[0x100 + textSize + dataSize];
        WriteHeaderUInt32(image, 0x00, 0x100);
        WriteHeaderUInt32(image, 0x48, textAddress);
        WriteHeaderUInt32(image, 0x90, textSize);
        WriteHeaderUInt32(image, 0xE0, entryPoint);
        BinaryPrimitives.WriteUInt32BigEndian(image.AsSpan(0x100), textInstruction);
        if (secondTextInstruction.HasValue)
        {
            BinaryPrimitives.WriteUInt32BigEndian(image.AsSpan(0x104), secondTextInstruction.Value);
        }

        if (dataSize != 0)
        {
            WriteHeaderUInt32(image, 0x1C, 0x100 + textSize);
            WriteHeaderUInt32(image, 0x64, dataAddress);
            WriteHeaderUInt32(image, 0xAC, dataSize);
        }

        return image;
    }

    private static byte[] CreateDolWithInstructions(uint textAddress, params uint[] instructions)
    {
        var textSize = checked((uint)instructions.Length * sizeof(uint));
        var image = new byte[0x100 + textSize];
        WriteHeaderUInt32(image, 0x00, 0x100);
        WriteHeaderUInt32(image, 0x48, textAddress);
        WriteHeaderUInt32(image, 0x90, textSize);
        WriteHeaderUInt32(image, 0xE0, textAddress);
        for (var index = 0; index < instructions.Length; index++)
        {
            BinaryPrimitives.WriteUInt32BigEndian(image.AsSpan(0x100 + index * sizeof(uint)), instructions[index]);
        }

        return image;
    }

    private static void WriteHeaderUInt32(byte[] image, int offset, uint value) =>
        BinaryPrimitives.WriteUInt32BigEndian(image.AsSpan(offset), value);

    private static uint EncodeXForm(uint target, uint first, uint second, uint extendedOpcode) =>
        (31u << 26) | (target << 21) | (first << 16) | (second << 11) | (extendedOpcode << 1);

    private static uint EncodeSprXForm(uint target, uint spr, uint extendedOpcode) =>
        (31u << 26) |
        (target << 21) |
        ((spr & 0x1Fu) << 16) |
        ((spr & 0x3E0u) << 6) |
        (extendedOpcode << 1);

    private static uint EncodePairedAForm(uint target, uint first, uint second, uint third, uint extendedOpcode) =>
        (4u << 26) |
        (target << 21) |
        (first << 16) |
        (second << 11) |
        (third << 6) |
        (extendedOpcode << 1);

    private static uint EncodePsqDForm(uint opcode, uint target, uint baseRegister, bool single, uint quantizationRegister, int displacement) =>
        (opcode << 26) |
        (target << 21) |
        (baseRegister << 16) |
        (single ? 0x8000u : 0u) |
        (quantizationRegister << 12) |
        ((uint)displacement & 0xFFFu);

    private static uint EncodePsqXForm(uint target, uint baseRegister, uint indexRegister, bool single, uint quantizationRegister, bool load, bool update) =>
        (4u << 26) |
        (target << 21) |
        (baseRegister << 16) |
        (indexRegister << 11) |
        (single ? 0x400u : 0u) |
        (quantizationRegister << 7) |
        ((uint)((load ? 6 : 7) | (update ? 0x20 : 0)) << 1);
}
