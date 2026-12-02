using System.Text;

namespace WSR.WiiCompiled.Recompiler;

public sealed class PowerPcCppRecompiler
{
    public string Compile(DolExecutable executable)
    {
        ArgumentNullException.ThrowIfNull(executable);

        var output = new StringBuilder();
        output.AppendLine("#include \"wsr_wii_runtime.hpp\"");
        output.AppendLine("#include <array>");
        output.AppendLine("#include <cmath>");
        output.AppendLine("#include <cstdint>");
        output.AppendLine("#include <cstring>");
        output.AppendLine("#include <stdexcept>");
        output.AppendLine("#include <string>");
        output.AppendLine("#include <vector>");
        output.AppendLine();
        output.AppendLine("namespace wsr_recomp {");
        output.AppendLine("struct State {");
        output.AppendLine("    std::array<std::uint32_t, 32> gpr{};");
        output.AppendLine("    std::array<double, 32> fpr{};");
        output.AppendLine("    std::uint32_t pc{};");
        output.AppendLine("    std::uint32_t lr{};");
        output.AppendLine("    std::uint32_t ctr{};");
        output.AppendLine("    std::uint32_t cr{};");
        output.AppendLine("    std::uint32_t xer{};");
        output.AppendLine("    std::uint32_t fpscr{};");
        output.AppendLine("    std::uint32_t msr{};");
        output.AppendLine("    std::uint32_t srr0{};");
        output.AppendLine("    std::uint32_t srr1{};");
        output.AppendLine("    std::uint32_t decrementer{};");
        output.AppendLine("    std::uint64_t timebase{};");
        output.AppendLine("    bool halted{};");
        output.AppendLine("    wsr::runtime::WiiRuntime runtime{};");
        output.AppendLine("};");
        output.AppendLine();
        output.AppendLine("void set_cr_field(State& state, std::uint32_t field, bool less, bool greater, bool equal) {");
        output.AppendLine("    const std::uint32_t value = (less ? 8u : 0u) | (greater ? 4u : 0u) |");
        output.AppendLine("        (equal ? 2u : 0u) | ((state.xer >> 31) & 1u);");
        output.AppendLine("    const std::uint32_t shift = 28u - field * 4u;");
        output.AppendLine("    const std::uint32_t mask = 0xFu << shift;");
        output.AppendLine("    state.cr = (state.cr & ~mask) | (value << shift);");
        output.AppendLine("}");
        output.AppendLine("void update_cr0(State& state, std::uint32_t value) {");
        output.AppendLine("    set_cr_field(state, 0u, static_cast<std::int32_t>(value) < 0,");
        output.AppendLine("        false, value == 0u);");
        output.AppendLine("    if (static_cast<std::int32_t>(value) > 0) {");
        output.AppendLine("        state.cr |= 0x40000000u;");
        output.AppendLine("    }");
        output.AppendLine("}");
        output.AppendLine("std::uint32_t rotate_left(std::uint32_t value, std::uint32_t shift) {");
        output.AppendLine("    shift &= 31u;");
        output.AppendLine("    return (value << shift) | (value >> ((32u - shift) & 31u));");
        output.AppendLine("}");
        output.AppendLine("std::uint32_t count_leading_zeros(std::uint32_t value) {");
        output.AppendLine("    if (value == 0u) return 32u;");
        output.AppendLine("    std::uint32_t count = 0u;");
        output.AppendLine("    while ((value & 0x80000000u) == 0u) { value <<= 1; ++count; }");
        output.AppendLine("    return count;");
        output.AppendLine("}");
        output.AppendLine("float float_from_bits(std::uint32_t bits) {");
        output.AppendLine("    float value; std::memcpy(&value, &bits, sizeof(value)); return value;");
        output.AppendLine("}");
        output.AppendLine("std::uint32_t float_to_bits(float value) {");
        output.AppendLine("    std::uint32_t bits; std::memcpy(&bits, &value, sizeof(bits)); return bits;");
        output.AppendLine("}");
        output.AppendLine("double double_from_bits(std::uint64_t bits) {");
        output.AppendLine("    double value; std::memcpy(&value, &bits, sizeof(value)); return value;");
        output.AppendLine("}");
        output.AppendLine("std::uint64_t double_to_bits(double value) {");
        output.AppendLine("    std::uint64_t bits; std::memcpy(&bits, &value, sizeof(bits)); return bits;");
        output.AppendLine("}");
        output.AppendLine("void update_fprf(State& state, double value) {");
        output.AppendLine("    const std::uint32_t condition = std::isnan(value) ? 1u :");
        output.AppendLine("        (value < 0.0 ? 8u : (value > 0.0 ? 4u : 2u));");
        output.AppendLine("    state.fpscr = (state.fpscr & ~0x0000F000u) | (condition << 12);");
        output.AppendLine("}");
        output.AppendLine("void set_fp_cr_field(State& state, std::uint32_t field, double left, double right) {");
        output.AppendLine("    const std::uint32_t value = std::isnan(left) || std::isnan(right) ? 1u :");
        output.AppendLine("        (left < right ? 8u : (left > right ? 4u : 2u));");
        output.AppendLine("    const std::uint32_t shift = 28u - field * 4u;");
        output.AppendLine("    const std::uint32_t mask = 0xFu << shift;");
        output.AppendLine("    state.cr = (state.cr & ~mask) | (value << shift);");
        output.AppendLine("}");
        output.AppendLine("std::uint32_t add_with_carry(State& state, std::uint32_t left, std::uint32_t right) {");
        output.AppendLine("    const std::uint64_t result = static_cast<std::uint64_t>(left) + right;");
        output.AppendLine("    state.xer = (state.xer & ~0x20000000u) |");
        output.AppendLine("        ((result >> 32) != 0u ? 0x20000000u : 0u);");
        output.AppendLine("    return static_cast<std::uint32_t>(result);");
        output.AppendLine("}");
        output.AppendLine("std::uint32_t subtract_with_carry(State& state, std::uint32_t left, std::uint32_t right) {");
        output.AppendLine("    state.xer = (state.xer & ~0x20000000u) | (left >= right ? 0x20000000u : 0u);");
        output.AppendLine("    return left - right;");
        output.AppendLine("}");
        output.AppendLine("std::uint32_t arithmetic_shift_right(State& state, std::uint32_t value, std::uint32_t shift) {");
        output.AppendLine("    shift &= 63u;");
        output.AppendLine("    const bool negative = (value & 0x80000000u) != 0u;");
        output.AppendLine("    bool carry = false;");
        output.AppendLine("    std::uint32_t result;");
        output.AppendLine("    if (shift == 0u) result = value;");
        output.AppendLine("    else if (shift < 32u) {");
        output.AppendLine("        const std::uint32_t discarded = value & ((1u << shift) - 1u);");
        output.AppendLine("        carry = negative && discarded != 0u;");
        output.AppendLine("        result = value >> shift;");
        output.AppendLine("        if (negative) result |= ~0u << (32u - shift);");
        output.AppendLine("    } else {");
        output.AppendLine("        carry = negative && value != 0xFFFFFFFFu;");
        output.AppendLine("        result = negative ? 0xFFFFFFFFu : 0u;");
        output.AppendLine("    }");
        output.AppendLine("    state.xer = (state.xer & ~0x20000000u) | (carry ? 0x20000000u : 0u);");
        output.AppendLine("    return result;");
        output.AppendLine("}");
        output.AppendLine("void set_cr_bit(State& state, std::uint32_t bit, bool value) {");
        output.AppendLine("    const std::uint32_t mask = 1u << (31u - bit);");
        output.AppendLine("    state.cr = value ? (state.cr | mask) : (state.cr & ~mask);");
        output.AppendLine("}");
        output.AppendLine("std::uint32_t rotate_mask(std::uint32_t begin, std::uint32_t end) {");
        output.AppendLine("    std::uint32_t mask = 0u;");
        output.AppendLine("    for (std::uint32_t bit = begin & 31u;; bit = (bit + 1u) & 31u) {");
        output.AppendLine("        mask |= 1u << (31u - bit);");
        output.AppendLine("        if (bit == (end & 31u)) break;");
        output.AppendLine("    }");
        output.AppendLine("    return mask;");
        output.AppendLine("}");
        output.AppendLine();
        output.AppendLine("bool branch_condition(State& state, std::uint32_t bo, std::uint32_t bi) {");
        output.AppendLine("    bool ctr_ok = true;");
        output.AppendLine("    if ((bo & 0x04u) == 0) {");
        output.AppendLine("        --state.ctr;");
        output.AppendLine("        ctr_ok = ((state.ctr != 0) != ((bo & 0x02u) != 0));");
        output.AppendLine("    }");
        output.AppendLine("    const bool cond_ok = (bo & 0x10u) != 0 ||");
        output.AppendLine("        (((state.cr >> (31u - bi)) & 1u) == ((bo >> 3) & 1u));");
        output.AppendLine("    return ctr_ok && cond_ok;");
        output.AppendLine("}");
        output.AppendLine();

        var textSections = executable.Sections
            .Where(section => section.IsExecutable)
            .ToArray();
        foreach (var section in textSections)
        {
            CompileTextSection(output, section);
        }

        CompileImageLoader(output, executable);
        CompileDispatcher(output, textSections);
        output.AppendLine("} // namespace wsr_recomp");
        return output.ToString();
    }

    private static void CompileImageLoader(StringBuilder output, DolExecutable executable)
    {
        output.AppendLine("void load_image(State& state) {");
        foreach (var section in executable.Sections)
        {
            var bytes = section.Contents.ToArray();
            output.AppendLine($"    static constexpr std::uint8_t {section.Name}_data[] = {{");
            for (var offset = 0; offset < bytes.Length; offset += 16)
            {
                var line = string.Join(", ", bytes
                    .Skip(offset)
                    .Take(Math.Min(16, bytes.Length - offset))
                    .Select(value => $"0x{value:X2}u"));
                output.AppendLine($"        {line},");
            }

            output.AppendLine("    };");
            output.AppendLine(
                $"    state.runtime.Memory().WriteBytes(0x{section.LoadAddress:X8}u, {section.Name}_data, sizeof({section.Name}_data));");
        }

        if (executable.BssSize != 0)
        {
            output.AppendLine($"    std::vector<std::uint8_t> bss({executable.BssSize}u);");
            output.AppendLine(
                $"    state.runtime.Memory().WriteBytes(0x{executable.BssAddress:X8}u, bss.data(), bss.size());");
        }

        output.AppendLine($"    state.pc = 0x{executable.EntryPoint:X8}u;");
        output.AppendLine("}");
        output.AppendLine();
    }

    private static void CompileTextSection(StringBuilder output, DolSection section)
    {
        if (section.Contents.Length % sizeof(uint) != 0)
        {
            throw new InvalidDataException($"Executable section {section.Name} is not word-aligned in size.");
        }

        if ((section.LoadAddress & 3) != 0)
        {
            throw new InvalidDataException($"Executable section {section.Name} has an unaligned load address.");
        }

        output.AppendLine($"void {section.Name}(State& state) {{");
        output.AppendLine("    switch (state.pc) {");

        var instructions = section.Contents.Span;
        for (var offset = 0; offset < instructions.Length; offset += sizeof(uint))
        {
            var address = unchecked(section.LoadAddress + (uint)offset);
            var instruction = ReadBigEndianUInt32(instructions.Slice(offset, sizeof(uint)));
            output.AppendLine($"    case 0x{address:X8}u: {{");
            output.AppendLine($"        {TranslateInstruction(address, instruction)}");
            output.AppendLine("        return;");
            output.AppendLine("    }");
        }

        output.AppendLine("    default:");
        output.AppendLine("        return;");
        output.AppendLine("    }");
        output.AppendLine("}");
        output.AppendLine();
    }

    private static void CompileDispatcher(StringBuilder output, IReadOnlyList<DolSection> textSections)
    {
        output.AppendLine("void execute_one(State& state) {");
        output.AppendLine("    switch (state.pc) {");

        foreach (var section in textSections)
        {
            for (var offset = 0; offset < section.Contents.Length; offset += sizeof(uint))
            {
                var address = unchecked(section.LoadAddress + (uint)offset);
                output.AppendLine($"    case 0x{address:X8}u: {section.Name}(state); return;");
            }
        }

        output.AppendLine("    default: throw std::runtime_error(\"PowerPC program counter is outside compiled text: 0x\" + std::to_string(state.pc));");
        output.AppendLine("    }");
        output.AppendLine("}");
        output.AppendLine();
        output.AppendLine("std::uint64_t run(State& state, std::uint64_t budget) {");
        output.AppendLine("    std::uint64_t executed = 0;");
        output.AppendLine("    while (executed < budget && !state.halted) {");
        output.AppendLine("        execute_one(state);");
        output.AppendLine("        ++state.timebase;");
        output.AppendLine("        --state.decrementer;");
        output.AppendLine("        ++executed;");
        output.AppendLine("    }");
        output.AppendLine("    return executed;");
        output.AppendLine("}");
        output.AppendLine();
    }

    private static string TranslateInstruction(uint address, uint instruction)
    {
        var opcode = instruction >> 26;
        var target = (int)((instruction >> 21) & 0x1F);
        var sourceOrBase = (int)((instruction >> 16) & 0x1F);
        var immediate = (ushort)instruction;
        var nextAddress = unchecked(address + sizeof(uint));

        switch (opcode)
        {
            case 7:
                return $"state.gpr[{target}] = state.gpr[{sourceOrBase}] * 0x{SignExtend16(immediate):X8}u; state.pc = 0x{nextAddress:X8}u;";
            case 8:
                return $"state.gpr[{target}] = subtract_with_carry(state, 0x{SignExtend16(immediate):X8}u, state.gpr[{sourceOrBase}]); state.pc = 0x{nextAddress:X8}u;";
            case 10:
                return TranslateImmediateCompare(address, instruction, signed: false);
            case 11:
                return TranslateImmediateCompare(address, instruction, signed: true);
            case 12:
            case 13:
                return TranslateAddImmediateCarry(address, instruction, opcode == 13);
            case 14:
                return $"state.gpr[{target}] = {(sourceOrBase == 0 ? "0u" : $"state.gpr[{sourceOrBase}]")} + 0x{SignExtend16(immediate):X8}u; state.pc = 0x{nextAddress:X8}u;";
            case 15:
                var shiftedImmediate = unchecked((uint)((int)(short)immediate << 16));
                return $"state.gpr[{target}] = {(sourceOrBase == 0 ? "0u" : $"state.gpr[{sourceOrBase}]")} + 0x{shiftedImmediate:X8}u; state.pc = 0x{nextAddress:X8}u;";
            case 16:
                return TranslateConditionalBranch(address, instruction);
            case 18:
                return TranslateBranch(address, instruction);
            case 19:
                return TranslateConditionRegisterInstruction(address, instruction);
            case 20:
                return TranslateRotateAndMaskInsert(instruction);
            case 21:
                return TranslateRotateAndMask(instruction);
            case 23:
                return TranslateRotateAndMaskVariable(instruction);
            case 28:
                return $"state.gpr[{sourceOrBase}] = state.gpr[{target}] & 0x{immediate:X4}u; update_cr0(state, state.gpr[{sourceOrBase}]); state.pc = 0x{nextAddress:X8}u;";
            case 29:
                return $"state.gpr[{sourceOrBase}] = state.gpr[{target}] & 0x{(uint)immediate << 16:X8}u; update_cr0(state, state.gpr[{sourceOrBase}]); state.pc = 0x{nextAddress:X8}u;";
            case 31:
                return TranslateIntegerRegisterInstruction(address, instruction);
            case >= 48 and <= 55:
                return TranslateFloatingLoadStore(address, instruction, opcode);
            case >= 32 and <= 47:
                return TranslateLoadStore(address, instruction, opcode);
            case 59:
            case 63:
                return TranslateFloatingInstruction(address, instruction, opcode);
            case 24:
                return $"state.gpr[{sourceOrBase}] = state.gpr[{target}] | 0x{immediate:X4}u; state.pc = 0x{nextAddress:X8}u;";
            case 25:
                return $"state.gpr[{sourceOrBase}] = state.gpr[{target}] | 0x{(uint)immediate << 16:X8}u; state.pc = 0x{nextAddress:X8}u;";
            case 26:
                return $"state.gpr[{sourceOrBase}] = state.gpr[{target}] ^ 0x{immediate:X4}u; state.pc = 0x{nextAddress:X8}u;";
            case 27:
                return $"state.gpr[{sourceOrBase}] = state.gpr[{target}] ^ 0x{(uint)immediate << 16:X8}u; state.pc = 0x{nextAddress:X8}u;";
            default:
                throw new NotSupportedException(
                    $"Unsupported PowerPC instruction 0x{instruction:X8} at 0x{address:X8}.");
        }
    }

    private static string TranslateLoadStore(uint address, uint instruction, uint opcode)
    {
        var target = (instruction >> 21) & 0x1F;
        var baseRegister = (instruction >> 16) & 0x1F;
        var displacement = SignExtend16((ushort)instruction);
        var nextAddress = unchecked(address + sizeof(uint));
        var effectiveAddress = baseRegister == 0
            ? $"0x{displacement:X8}u"
            : $"state.gpr[{baseRegister}] + 0x{displacement:X8}u";
        var update = opcode is 33 or 35 or 37 or 39 or 41 or 43 or 45;
        if (update && (baseRegister == 0 || (opcode is 33 or 35 or 41 or 43) && target == baseRegister))
        {
            throw new NotSupportedException(
                $"Invalid update-form PowerPC instruction 0x{instruction:X8} at 0x{address:X8}.");
        }

        var operation = opcode switch
        {
            32 or 33 => $"state.gpr[{target}] = state.runtime.Memory().Read32(effective_address);",
            34 or 35 => $"state.gpr[{target}] = state.runtime.Memory().Read8(effective_address);",
            36 or 37 => $"state.runtime.Memory().Write32(effective_address, state.gpr[{target}]);",
            38 or 39 => $"state.runtime.Memory().Write8(effective_address, static_cast<std::uint8_t>(state.gpr[{target}]));",
            40 or 41 => $"state.gpr[{target}] = state.runtime.Memory().Read16(effective_address);",
            42 or 43 => $"state.gpr[{target}] = static_cast<std::uint32_t>(static_cast<std::int32_t>(static_cast<std::int16_t>(state.runtime.Memory().Read16(effective_address))));",
            44 or 45 => $"state.runtime.Memory().Write16(effective_address, static_cast<std::uint16_t>(state.gpr[{target}]));",
            46 => $"for (std::uint32_t reg = {target}u; reg < 32u; ++reg) state.gpr[reg] = state.runtime.Memory().Read32(effective_address + 4u * (reg - {target}u));",
            47 => $"for (std::uint32_t reg = {target}u; reg < 32u; ++reg) state.runtime.Memory().Write32(effective_address + 4u * (reg - {target}u), state.gpr[reg]);",
            _ => throw new NotSupportedException(
                $"Unsupported PowerPC load/store instruction 0x{instruction:X8} at 0x{address:X8}.")
        };
        var updateBase = update ? $" state.gpr[{baseRegister}] = effective_address;" : string.Empty;

        return $"const std::uint32_t effective_address = {effectiveAddress}; {operation}{updateBase} state.pc = 0x{nextAddress:X8}u;";
    }

    private static string TranslateFloatingLoadStore(uint address, uint instruction, uint opcode)
    {
        var target = (instruction >> 21) & 0x1F;
        var baseRegister = (instruction >> 16) & 0x1F;
        var displacement = SignExtend16((ushort)instruction);
        var nextAddress = unchecked(address + sizeof(uint));
        var effectiveAddress = baseRegister == 0
            ? $"0x{displacement:X8}u"
            : $"state.gpr[{baseRegister}] + 0x{displacement:X8}u";
        var update = opcode is 49 or 51 or 53 or 55;
        if (update && baseRegister == 0)
        {
            throw new NotSupportedException(
                $"Invalid floating-point update instruction 0x{instruction:X8} at 0x{address:X8}.");
        }

        var operation = opcode switch
        {
            48 or 49 => $"state.fpr[{target}] = static_cast<double>(float_from_bits(state.runtime.Memory().Read32(effective_address)));",
            50 or 51 => $"state.fpr[{target}] = double_from_bits(state.runtime.Memory().Read64(effective_address));",
            52 or 53 => $"state.runtime.Memory().Write32(effective_address, float_to_bits(static_cast<float>(state.fpr[{target}])));",
            54 or 55 => $"state.runtime.Memory().Write64(effective_address, double_to_bits(state.fpr[{target}]));",
            _ => throw new NotSupportedException(
                $"Unsupported floating-point load/store instruction 0x{instruction:X8} at 0x{address:X8}.")
        };
        var updateBase = update ? $" state.gpr[{baseRegister}] = effective_address;" : string.Empty;

        return $"const std::uint32_t effective_address = {effectiveAddress}; {operation}{updateBase} state.pc = 0x{nextAddress:X8}u;";
    }

    private static string TranslateFloatingInstruction(uint address, uint instruction, uint opcode)
    {
        var target = (instruction >> 21) & 0x1F;
        var first = (instruction >> 16) & 0x1F;
        var second = (instruction >> 11) & 0x1F;
        var third = (instruction >> 6) & 0x1F;
        var extendedOpcode = (instruction >> 1) & 0x3FF;
        var arithmeticOpcode = extendedOpcode & 0x1F;
        var record = (instruction & 1) != 0;
        var nextAddress = unchecked(address + sizeof(uint));
        var recordFprf = record ? $" update_fprf(state, state.fpr[{target}]);" : string.Empty;

        if (opcode == 63)
        {
            if (extendedOpcode is 0 or 32)
            {
                if ((instruction & 0x00200000) != 0)
                {
                    throw new NotSupportedException(
                        $"64-bit floating-point compare is not supported at 0x{address:X8}.");
                }

                return $"set_fp_cr_field(state, {(instruction >> 23) & 7}u, state.fpr[{first}], state.fpr[{second}]); state.pc = 0x{nextAddress:X8}u;";
            }

            var unaryOrMove = extendedOpcode switch
            {
                12 => $"state.fpr[{target}] = static_cast<double>(static_cast<float>(state.fpr[{second}]));",
                40 => $"state.fpr[{target}] = -state.fpr[{second}];",
                72 => $"state.fpr[{target}] = state.fpr[{second}];",
                136 => $"state.fpr[{target}] = -std::fabs(state.fpr[{second}]);",
                264 => $"state.fpr[{target}] = std::fabs(state.fpr[{second}]);",
                _ => null
            };
            if (unaryOrMove is not null)
            {
                return $"{unaryOrMove}{recordFprf} state.pc = 0x{nextAddress:X8}u;";
            }
        }

        var isSingle = opcode == 59;
        var result = arithmeticOpcode switch
        {
            18 => $"({FpuValue(first, isSingle)} / {FpuValue(second, isSingle)})",
            20 => $"({FpuValue(first, isSingle)} - {FpuValue(second, isSingle)})",
            21 => $"({FpuValue(first, isSingle)} + {FpuValue(second, isSingle)})",
            22 => $"std::sqrt({FpuValue(second, isSingle)})",
            23 => $"(state.fpr[{first}] >= 0.0 ? state.fpr[{second}] : state.fpr[{third}])",
            24 => $"(1.0 / {FpuValue(second, isSingle)})",
            25 => $"({FpuValue(first, isSingle)} * {FpuValue(third, isSingle)})",
            26 => $"(1.0 / std::sqrt({FpuValue(second, isSingle)}))",
            28 => $"std::fma({FpuValue(first, isSingle)}, {FpuValue(third, isSingle)}, -{FpuValue(second, isSingle)})",
            29 => $"std::fma({FpuValue(first, isSingle)}, {FpuValue(third, isSingle)}, {FpuValue(second, isSingle)})",
            30 => $"-std::fma({FpuValue(first, isSingle)}, {FpuValue(third, isSingle)}, -{FpuValue(second, isSingle)})",
            31 => $"-std::fma({FpuValue(first, isSingle)}, {FpuValue(third, isSingle)}, {FpuValue(second, isSingle)})",
            _ => throw new NotSupportedException(
                $"Unsupported floating-point instruction 0x{instruction:X8} at 0x{address:X8}.")
        };
        var convertedResult = isSingle ? $"static_cast<double>(static_cast<float>({result}))" : result;

        return $"state.fpr[{target}] = {convertedResult};{recordFprf} state.pc = 0x{nextAddress:X8}u;";
    }

    private static string FpuValue(uint register, bool single) =>
        single ? $"static_cast<float>(state.fpr[{register}])" : $"state.fpr[{register}]";

    private static string TranslateImmediateCompare(uint address, uint instruction, bool signed)
    {
        if ((instruction & 0x00200000) != 0)
        {
            throw new NotSupportedException("64-bit PowerPC compare instructions are not supported.");
        }

        var field = (instruction >> 23) & 7;
        var register = (instruction >> 16) & 0x1F;
        var immediate = (ushort)instruction;
        var left = $"state.gpr[{register}]";
        var right = signed
            ? $"0x{SignExtend16(immediate):X8}u"
            : $"0x{immediate:X4}u";
        var leftType = signed ? "std::int32_t" : "std::uint32_t";
        var nextAddress = unchecked(address + sizeof(uint));

        return $"set_cr_field(state, {field}u, static_cast<{leftType}>({left}) < static_cast<{leftType}>({right}), static_cast<{leftType}>({left}) > static_cast<{leftType}>({right}), {left} == {right}); state.pc = 0x{nextAddress:X8}u;";
    }

    private static string TranslateRotateAndMask(uint instruction)
    {
        var source = (instruction >> 21) & 0x1F;
        var target = (instruction >> 16) & 0x1F;
        var shift = (instruction >> 11) & 0x1F;
        var maskBegin = (instruction >> 6) & 0x1F;
        var maskEnd = (instruction >> 1) & 0x1F;
        var record = (instruction & 1) != 0;

        return $"state.gpr[{target}] = rotate_left(state.gpr[{source}], {shift}u) & rotate_mask({maskBegin}u, {maskEnd}u); {(record ? $"update_cr0(state, state.gpr[{target}]); " : string.Empty)}state.pc += {sizeof(uint)}u;";
    }

    private static string TranslateAddImmediateCarry(uint address, uint instruction, bool record)
    {
        var target = (instruction >> 21) & 0x1F;
        var baseRegister = (instruction >> 16) & 0x1F;
        var immediate = SignExtend16((ushort)instruction);
        var left = $"state.gpr[{baseRegister}]";
        var updateCr = record ? $" update_cr0(state, state.gpr[{target}]);" : string.Empty;
        var nextAddress = unchecked(address + sizeof(uint));

        return $"state.gpr[{target}] = add_with_carry(state, {left}, 0x{immediate:X8}u);{updateCr} state.pc = 0x{nextAddress:X8}u;";
    }

    private static string TranslateRotateAndMaskInsert(uint instruction)
    {
        var source = (instruction >> 21) & 0x1F;
        var target = (instruction >> 16) & 0x1F;
        var shift = (instruction >> 11) & 0x1F;
        var maskBegin = (instruction >> 6) & 0x1F;
        var maskEnd = (instruction >> 1) & 0x1F;
        var record = (instruction & 1) != 0;
        var mask = $"rotate_mask({maskBegin}u, {maskEnd}u)";

        return $"state.gpr[{target}] = (state.gpr[{target}] & ~{mask}) | (rotate_left(state.gpr[{source}], {shift}u) & {mask}); {(record ? $"update_cr0(state, state.gpr[{target}]); " : string.Empty)}state.pc += {sizeof(uint)}u;";
    }

    private static string TranslateRotateAndMaskVariable(uint instruction)
    {
        var source = (instruction >> 21) & 0x1F;
        var target = (instruction >> 16) & 0x1F;
        var shiftRegister = (instruction >> 11) & 0x1F;
        var maskBegin = (instruction >> 6) & 0x1F;
        var maskEnd = (instruction >> 1) & 0x1F;
        var record = (instruction & 1) != 0;

        return $"state.gpr[{target}] = rotate_left(state.gpr[{source}], state.gpr[{shiftRegister}] & 31u) & rotate_mask({maskBegin}u, {maskEnd}u); {(record ? $"update_cr0(state, state.gpr[{target}]); " : string.Empty)}state.pc += {sizeof(uint)}u;";
    }

    private static string TranslateIntegerRegisterInstruction(uint address, uint instruction)
    {
        var targetOrSource = (instruction >> 21) & 0x1F;
        var firstRegister = (instruction >> 16) & 0x1F;
        var secondRegister = (instruction >> 11) & 0x1F;
        var extendedOpcode = (instruction >> 1) & 0x3FF;
        var record = (instruction & 1) != 0;
        var nextAddress = unchecked(address + sizeof(uint));
        var updateRecord = record ? " update_cr0(state, state.gpr[" + firstRegister + "]);" : string.Empty;
        var updateArithmeticRecord = record ? " update_cr0(state, state.gpr[" + targetOrSource + "]);" : string.Empty;

        if (extendedOpcode is 0 or 32)
        {
            if ((instruction & 0x00200000) != 0)
            {
                throw new NotSupportedException($"64-bit PowerPC compare is not supported at 0x{address:X8}.");
            }

            var field = (instruction >> 23) & 7;
            var signed = extendedOpcode == 0;
            var type = signed ? "std::int32_t" : "std::uint32_t";
            return $"set_cr_field(state, {field}u, static_cast<{type}>(state.gpr[{firstRegister}]) < static_cast<{type}>(state.gpr[{secondRegister}]), static_cast<{type}>(state.gpr[{firstRegister}]) > static_cast<{type}>(state.gpr[{secondRegister}]), state.gpr[{firstRegister}] == state.gpr[{secondRegister}]); state.pc = 0x{nextAddress:X8}u;";
        }

        if (extendedOpcode == 339)
        {
            return TranslateMoveFromSpr(address, instruction, targetOrSource);
        }

        if (extendedOpcode == 467)
        {
            return TranslateMoveToSpr(address, instruction, targetOrSource);
        }

        if (extendedOpcode == 371)
        {
            var tbr = DecodeSpr(instruction);
            var expression = tbr switch
            {
                268 => "static_cast<std::uint32_t>(state.timebase)",
                269 => "static_cast<std::uint32_t>(state.timebase >> 32)",
                _ => throw new NotSupportedException($"Unsupported time-base register {tbr} at 0x{address:X8}.")
            };
            return $"state.gpr[{targetOrSource}] = {expression}; state.pc = 0x{nextAddress:X8}u;";
        }

        if (extendedOpcode == 19)
        {
            return $"state.gpr[{targetOrSource}] = state.cr; state.pc = 0x{nextAddress:X8}u;";
        }

        if (extendedOpcode == 144)
        {
            var mask = (instruction >> 12) & 0xFF;
            var statements = new StringBuilder();
            for (var field = 0; field < 8; field++)
            {
                if ((mask & (0x80 >> field)) != 0)
                {
                    var shift = 28 - field * 4;
                    statements.Append($"state.cr = (state.cr & ~(0xFu << {shift})) | (state.gpr[{targetOrSource}] & (0xFu << {shift})); ");
                }
            }

            return $"{statements}state.pc = 0x{nextAddress:X8}u;";
        }

        if (extendedOpcode is 83 or 146)
        {
            return extendedOpcode == 83
                ? $"state.gpr[{targetOrSource}] = state.msr; state.pc = 0x{nextAddress:X8}u;"
                : $"state.msr = state.gpr[{targetOrSource}]; state.pc = 0x{nextAddress:X8}u;";
        }

        return extendedOpcode switch
        {
            28 => $"state.gpr[{firstRegister}] = state.gpr[{targetOrSource}] & state.gpr[{secondRegister}];{updateRecord} state.pc = 0x{nextAddress:X8}u;",
            60 => $"state.gpr[{firstRegister}] = state.gpr[{targetOrSource}] & ~state.gpr[{secondRegister}];{updateRecord} state.pc = 0x{nextAddress:X8}u;",
            8 => $"state.gpr[{targetOrSource}] = subtract_with_carry(state, state.gpr[{secondRegister}], state.gpr[{firstRegister}]);{updateArithmeticRecord} state.pc = 0x{nextAddress:X8}u;",
            10 => $"state.gpr[{targetOrSource}] = add_with_carry(state, state.gpr[{firstRegister}], state.gpr[{secondRegister}]);{updateArithmeticRecord} state.pc = 0x{nextAddress:X8}u;",
            40 => $"state.gpr[{targetOrSource}] = state.gpr[{secondRegister}] - state.gpr[{firstRegister}];{updateArithmeticRecord} state.pc = 0x{nextAddress:X8}u;",
            266 => $"state.gpr[{targetOrSource}] = state.gpr[{firstRegister}] + state.gpr[{secondRegister}];{updateArithmeticRecord} state.pc = 0x{nextAddress:X8}u;",
            24 => $"state.gpr[{firstRegister}] = (state.gpr[{secondRegister}] & 0x20u) != 0u ? 0u : state.gpr[{targetOrSource}] << (state.gpr[{secondRegister}] & 0x1Fu);{updateRecord} state.pc = 0x{nextAddress:X8}u;",
            536 => $"state.gpr[{firstRegister}] = (state.gpr[{secondRegister}] & 0x20u) != 0u ? 0u : state.gpr[{targetOrSource}] >> (state.gpr[{secondRegister}] & 0x1Fu);{updateRecord} state.pc = 0x{nextAddress:X8}u;",
            792 => $"state.gpr[{firstRegister}] = arithmetic_shift_right(state, state.gpr[{targetOrSource}], state.gpr[{secondRegister}] & 0x3Fu);{updateRecord} state.pc = 0x{nextAddress:X8}u;",
            824 => $"state.gpr[{firstRegister}] = arithmetic_shift_right(state, state.gpr[{targetOrSource}], {secondRegister}u);{updateRecord} state.pc = 0x{nextAddress:X8}u;",
            316 => $"state.gpr[{firstRegister}] = state.gpr[{targetOrSource}] ^ state.gpr[{secondRegister}];{updateRecord} state.pc = 0x{nextAddress:X8}u;",
            284 => $"state.gpr[{firstRegister}] = ~(state.gpr[{targetOrSource}] ^ state.gpr[{secondRegister}]);{updateRecord} state.pc = 0x{nextAddress:X8}u;",
            444 => $"state.gpr[{firstRegister}] = state.gpr[{targetOrSource}] | state.gpr[{secondRegister}];{updateRecord} state.pc = 0x{nextAddress:X8}u;",
            124 => $"state.gpr[{firstRegister}] = ~(state.gpr[{targetOrSource}] | state.gpr[{secondRegister}]);{updateRecord} state.pc = 0x{nextAddress:X8}u;",
            476 => $"state.gpr[{firstRegister}] = ~(state.gpr[{targetOrSource}] & state.gpr[{secondRegister}]);{updateRecord} state.pc = 0x{nextAddress:X8}u;",
            26 => $"state.gpr[{firstRegister}] = count_leading_zeros(state.gpr[{targetOrSource}]);{updateRecord} state.pc = 0x{nextAddress:X8}u;",
            954 => $"state.gpr[{firstRegister}] = static_cast<std::uint32_t>(static_cast<std::int32_t>(static_cast<std::int8_t>(state.gpr[{targetOrSource}])));{updateRecord} state.pc = 0x{nextAddress:X8}u;",
            922 => $"state.gpr[{firstRegister}] = static_cast<std::uint32_t>(static_cast<std::int32_t>(static_cast<std::int16_t>(state.gpr[{targetOrSource}])));{updateRecord} state.pc = 0x{nextAddress:X8}u;",
            _ => throw new NotSupportedException(
                $"Unsupported PowerPC instruction 0x{instruction:X8} at 0x{address:X8}.")
        };
    }

    private static string TranslateConditionalBranch(uint address, uint instruction)
    {
        var branchOptions = (instruction >> 21) & 0x1F;
        var conditionBit = (instruction >> 16) & 0x1F;
        var displacement = (int)(instruction & 0xFFFC);
        if ((displacement & 0x8000) != 0)
        {
            displacement |= unchecked((int)0xFFFF0000);
        }

        var targetAddress = GetBranchTarget(address, instruction, displacement);
        var nextAddress = unchecked(address + sizeof(uint));
        var link = (instruction & 1) != 0;
        var linkUpdate = link ? $"state.lr = 0x{nextAddress:X8}u; " : string.Empty;

        return $"{linkUpdate}if (branch_condition(state, {branchOptions}u, {conditionBit}u)) state.pc = 0x{targetAddress:X8}u; else state.pc = 0x{nextAddress:X8}u;";
    }

    private static string TranslateBranch(uint address, uint instruction)
    {
        var displacement = SignExtend(instruction & 0x03FFFFFC, 26);
        var targetAddress = GetBranchTarget(address, instruction, displacement);
        var link = (instruction & 1) != 0;
        var nextAddress = unchecked(address + sizeof(uint));

        return $"{(link ? $"state.lr = 0x{nextAddress:X8}u; " : string.Empty)}state.pc = 0x{targetAddress:X8}u;";
    }

    private static string TranslateConditionRegisterInstruction(uint address, uint instruction)
    {
        var extendedOpcode = (instruction >> 1) & 0x3FF;
        if (extendedOpcode is 16 or 528)
        {
            return TranslateBranchToRegister(address, instruction);
        }

        var nextAddress = unchecked(address + sizeof(uint));
        if (extendedOpcode == 0)
        {
            var destinationField = (instruction >> 23) & 7;
            var sourceField = (instruction >> 18) & 7;
            var destinationShift = 28 - (int)destinationField * 4;
            var sourceShift = 28 - (int)sourceField * 4;
            return $"const std::uint32_t cr_field = (state.cr >> {sourceShift}) & 0xFu; state.cr = (state.cr & ~(0xFu << {destinationShift})) | (cr_field << {destinationShift}); state.pc = 0x{nextAddress:X8}u;";
        }

        if (extendedOpcode == 50)
        {
            return $"state.msr = state.srr1; state.pc = state.srr0 & ~3u;";
        }

        if (extendedOpcode == 150)
        {
            return $"state.pc = 0x{nextAddress:X8}u;";
        }

        var targetBit = (instruction >> 21) & 0x1F;
        var firstBit = (instruction >> 16) & 0x1F;
        var secondBit = (instruction >> 11) & 0x1F;
        var expression = extendedOpcode switch
        {
            33 => $"(((state.cr >> (31u - {firstBit}u)) & 1u) == 0u && ((state.cr >> (31u - {secondBit}u)) & 1u) == 0u)",
            129 => $"(((state.cr >> (31u - {firstBit}u)) & 1u) != 0u && ((state.cr >> (31u - {secondBit}u)) & 1u) == 0u)",
            193 => $"(((state.cr >> (31u - {firstBit}u)) ^ (state.cr >> (31u - {secondBit}u))) & 1u) != 0u",
            225 => $"(((state.cr >> (31u - {firstBit}u)) & (state.cr >> (31u - {secondBit}u))) & 1u) == 0u",
            257 => $"(((state.cr >> (31u - {firstBit}u)) & (state.cr >> (31u - {secondBit}u))) & 1u) != 0u",
            289 => $"(((state.cr >> (31u - {firstBit}u)) ^ (state.cr >> (31u - {secondBit}u))) & 1u) == 0u",
            417 => $"(((state.cr >> (31u - {firstBit}u)) | ~(state.cr >> (31u - {secondBit}u))) & 1u) != 0u",
            449 => $"(((state.cr >> (31u - {firstBit}u)) | (state.cr >> (31u - {secondBit}u))) & 1u) != 0u",
            _ => throw new NotSupportedException(
                $"Unsupported condition-register instruction 0x{instruction:X8} at 0x{address:X8}.")
        };

        return $"set_cr_bit(state, {targetBit}u, {expression}); state.pc = 0x{nextAddress:X8}u;";
    }

    private static string TranslateMoveFromSpr(uint address, uint instruction, uint target)
    {
        var spr = DecodeSpr(instruction);
        var expression = spr switch
        {
            1 => "state.xer",
            8 => "state.lr",
            9 => "state.ctr",
            22 => "state.decrementer",
            26 => "state.srr0",
            27 => "state.srr1",
            287 => "0x00083214u",
            _ => throw new NotSupportedException($"Unsupported SPR {spr} read at 0x{address:X8}.")
        };
        var nextAddress = unchecked(address + sizeof(uint));

        return $"state.gpr[{target}] = {expression}; state.pc = 0x{nextAddress:X8}u;";
    }

    private static string TranslateMoveToSpr(uint address, uint instruction, uint source)
    {
        var spr = DecodeSpr(instruction);
        var destination = spr switch
        {
            1 => "state.xer",
            8 => "state.lr",
            9 => "state.ctr",
            22 => "state.decrementer",
            26 => "state.srr0",
            27 => "state.srr1",
            _ => throw new NotSupportedException($"Unsupported SPR {spr} write at 0x{address:X8}.")
        };
        var nextAddress = unchecked(address + sizeof(uint));

        return $"{destination} = state.gpr[{source}]; state.pc = 0x{nextAddress:X8}u;";
    }

    private static uint DecodeSpr(uint instruction) =>
        ((instruction >> 16) & 0x1F) | ((instruction >> 6) & 0x3E0);

    private static string TranslateBranchToRegister(uint address, uint instruction)
    {
        var extendedOpcode = (instruction >> 1) & 0x3FF;
        var branchOptions = (instruction >> 21) & 0x1F;
        var conditionBit = (instruction >> 16) & 0x1F;
        var targetRegister = extendedOpcode switch
        {
            16 => "lr",
            528 => "ctr",
            _ => throw new NotSupportedException(
                $"Unsupported PowerPC branch instruction 0x{instruction:X8} at 0x{address:X8}.")
        };

        var nextAddress = unchecked(address + sizeof(uint));
        var link = (instruction & 1) != 0;
        var linkUpdate = link ? $"state.lr = 0x{nextAddress:X8}u; " : string.Empty;

        return $"const std::uint32_t target = state.{targetRegister} & ~3u; {linkUpdate}if (branch_condition(state, {branchOptions}u, {conditionBit}u)) state.pc = target; else state.pc = 0x{nextAddress:X8}u;";
    }

    private static uint GetBranchTarget(uint address, uint instruction, int displacement)
    {
        var absolute = (instruction & 2) != 0;
        return absolute
            ? unchecked((uint)displacement)
            : unchecked(address + (uint)displacement);
    }

    private static int SignExtend(uint value, int bitCount)
    {
        var shift = 32 - bitCount;
        return (int)(value << shift) >> shift;
    }

    private static uint SignExtend16(ushort value) =>
        unchecked((uint)(int)(short)value);

    private static uint ReadBigEndianUInt32(ReadOnlySpan<byte> bytes) =>
        ((uint)bytes[0] << 24) |
        ((uint)bytes[1] << 16) |
        ((uint)bytes[2] << 8) |
        bytes[3];
}
