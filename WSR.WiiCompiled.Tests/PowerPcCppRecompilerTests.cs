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
    public void RecompilerFailsExplicitlyOnUnsupportedInstructions()
    {
        var image = CreateDol(
            textAddress: 0x80003100,
            textInstruction: 0x7C0007FE,
            dataAddress: 0,
            entryPoint: 0x80003100);

        var exception = Assert.Throws<NotSupportedException>(
            () => new PowerPcCppRecompiler().Compile(DolExecutable.Parse(image)));

        Assert.Contains("0x7C0007FE", exception.Message);
        Assert.Contains("0x80003100", exception.Message);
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

        Assert.Contains("std::array<double, 32> fpr{}", output);
        Assert.Contains("state.fpr[1] = static_cast<double>(static_cast<float>", output);
        Assert.Contains("state.runtime.Memory().Write32(effective_address, float_to_bits", output);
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
}
