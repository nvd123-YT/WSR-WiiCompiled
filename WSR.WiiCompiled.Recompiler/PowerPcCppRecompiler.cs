using System.Text;

namespace WSR.WiiCompiled.Recompiler;

public sealed class PowerPcCppRecompiler
{
    public string Compile(DolExecutable executable, Action<string>? reportProgress = null)
    {
        ArgumentNullException.ThrowIfNull(executable);

        var output = new StringBuilder();
        output.AppendLine("#include \"wsr_wii_runtime.hpp\"");
        output.AppendLine("#include <algorithm>");
        output.AppendLine("#include <array>");
        output.AppendLine("#include <cmath>");
        output.AppendLine("#include <cstdint>");
        output.AppendLine("#include <cstring>");
        output.AppendLine("#include <iomanip>");
        output.AppendLine("#include <limits>");
        output.AppendLine("#include <sstream>");
        output.AppendLine("#include <stdexcept>");
        output.AppendLine("#include <string>");
        output.AppendLine("#include <vector>");
        output.AppendLine();
        output.AppendLine("namespace wsr_recomp {");
        output.AppendLine("struct Fpr {");
        output.AppendLine("    std::uint64_t bits{};");
        output.AppendLine("    Fpr& operator=(double value) { std::memcpy(&bits, &value, sizeof(value)); return *this; }");
        output.AppendLine("    operator double() const { double value; std::memcpy(&value, &bits, sizeof(value)); return value; }");
        output.AppendLine("};");
        output.AppendLine("struct State {");
        output.AppendLine("    std::array<std::uint32_t, 32> gpr{};");
        output.AppendLine("    std::array<Fpr, 32> fpr{};");
        output.AppendLine("    std::array<std::uint32_t, 8> gqr{};");
        output.AppendLine("    std::array<std::uint32_t, 1024> spr{};");
        output.AppendLine("    std::array<std::uint32_t, 16> segment_registers{};");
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
        output.AppendLine("    std::uint32_t reservation_address{};");
        output.AppendLine("    bool reservation_valid{};");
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
        output.AppendLine("float paired_lane(const State& state, std::uint32_t reg, std::uint32_t lane) {");
        output.AppendLine("    const std::uint32_t bits = lane == 0u ? static_cast<std::uint32_t>(state.fpr[reg].bits >> 32) :");
        output.AppendLine("        static_cast<std::uint32_t>(state.fpr[reg].bits);");
        output.AppendLine("    return float_from_bits(bits);");
        output.AppendLine("}");
        output.AppendLine("void set_paired(State& state, std::uint32_t reg, float lane0, float lane1) {");
        output.AppendLine("    state.fpr[reg].bits = (static_cast<std::uint64_t>(float_to_bits(lane0)) << 32) | float_to_bits(lane1);");
        output.AppendLine("}");
        output.AppendLine("void update_fprf(State& state, double value) {");
        output.AppendLine("    const std::uint32_t condition = std::isnan(value) ? 1u :");
        output.AppendLine("        (value < 0.0 ? 8u : (value > 0.0 ? 4u : 2u));");
        output.AppendLine("    state.fpscr = (state.fpscr & ~0x0000F000u) | (condition << 12);");
        output.AppendLine("}");
        output.AppendLine("void update_cr1(State& state) {");
        output.AppendLine("    state.cr = (state.cr & 0x0FFFFFFFu) | (state.fpscr & 0xF0000000u);");
        output.AppendLine("}");
        output.AppendLine("void update_fpscr_summary(State& state) {");
        output.AppendLine("    const bool invalid = (state.fpscr & 0x01F80700u) != 0u;");
        output.AppendLine("    const bool enabled = ((state.fpscr >> 22) & (state.fpscr & 0xF8u)) != 0u;");
        output.AppendLine("    state.fpscr = (state.fpscr & ~0x60000000u) |");
        output.AppendLine("        (invalid ? 0x20000000u : 0u) | (enabled ? 0x40000000u : 0u);");
        output.AppendLine("}");
        output.AppendLine("void set_fpscr_exception(State& state, std::uint32_t flags) {");
        output.AppendLine("    state.fpscr |= flags | 0x80000000u;");
        output.AppendLine("    update_fpscr_summary(state);");
        output.AppendLine("}");
        output.AppendLine("void convert_to_integer_word(State& state, std::uint32_t target, double value, bool truncate) {");
        output.AppendLine("    double rounded = value;");
        output.AppendLine("    if (truncate) rounded = std::trunc(value);");
        output.AppendLine("    else switch (state.fpscr & 3u) {");
        output.AppendLine("    case 0u: rounded = std::nearbyint(value); break;");
        output.AppendLine("    case 1u: rounded = std::trunc(value); break;");
        output.AppendLine("    case 2u: rounded = std::ceil(value); break;");
        output.AppendLine("    case 3u: rounded = std::floor(value); break;");
        output.AppendLine("    }");
        output.AppendLine("    std::uint32_t result;");
        output.AppendLine("    bool exception = false;");
        output.AppendLine("    if (std::isnan(value)) {");
        output.AppendLine("        const auto bits = double_to_bits(value);");
        output.AppendLine("        if ((bits & 0x0008000000000000ull) == 0u) set_fpscr_exception(state, 0x01000000u);");
        output.AppendLine("        result = 0x80000000u; set_fpscr_exception(state, 0x00000100u); exception = true;");
        output.AppendLine("    } else if (rounded >= 2147483648.0) {");
        output.AppendLine("        result = 0x7FFFFFFFu; set_fpscr_exception(state, 0x00000100u); exception = true;");
        output.AppendLine("    } else if (rounded < -2147483648.0) {");
        output.AppendLine("        result = 0x80000000u; set_fpscr_exception(state, 0x00000100u); exception = true;");
        output.AppendLine("    } else {");
        output.AppendLine("        const auto integer = static_cast<std::int32_t>(rounded);");
        output.AppendLine("        result = static_cast<std::uint32_t>(integer);");
        output.AppendLine("        state.fpscr &= ~0x00006000u;");
        output.AppendLine("        if (static_cast<double>(integer) != value) {");
        output.AppendLine("            set_fpscr_exception(state, 0x02000000u);");
        output.AppendLine("            state.fpscr |= 0x00004000u;");
        output.AppendLine("            if (std::fabs(static_cast<double>(integer)) > std::fabs(value)) state.fpscr |= 0x00002000u;");
        output.AppendLine("        }");
        output.AppendLine("    }");
        output.AppendLine("    if (exception) state.fpscr &= ~0x00006000u;");
        output.AppendLine("    update_fpscr_summary(state);");
        output.AppendLine("    if (!exception || (state.fpscr & 0x80u) == 0u) {");
        output.AppendLine("        state.fpr[target].bits = 0xFFF8000000000000ull | result |");
        output.AppendLine("            ((result == 0u && std::signbit(value)) ? 0x0000000100000000ull : 0ull);");
        output.AppendLine("    }");
        output.AppendLine("}");
        output.AppendLine("int signed_six(std::uint32_t value) {");
        output.AppendLine("    value &= 0x3Fu; return (value & 0x20u) != 0u ? static_cast<int>(value) - 64 : static_cast<int>(value);");
        output.AppendLine("}");
        output.AppendLine("std::uint32_t quantized_type(std::uint32_t gqr, bool store) {");
        output.AppendLine("    return store ? (gqr & 7u) : ((gqr >> 16) & 7u);");
        output.AppendLine("}");
        output.AppendLine("std::uint32_t quantized_width(std::uint32_t gqr, bool store) {");
        output.AppendLine("    switch (quantized_type(gqr, store)) {");
        output.AppendLine("    case 0u: case 4u: return 1u;");
        output.AppendLine("    case 1u: case 5u: return 2u;");
        output.AppendLine("    case 2u: return 4u;");
        output.AppendLine("    default: throw std::invalid_argument(\"Unsupported GQR quantization type.\");");
        output.AppendLine("    }");
        output.AppendLine("}");
        output.AppendLine("float dequantize_value(wsr::runtime::AddressSpace& memory, std::uint32_t address, std::uint32_t gqr) {");
        output.AppendLine("    const std::uint32_t type = quantized_type(gqr, false);");
        output.AppendLine("    const int scale = signed_six(gqr >> 24);");
        output.AppendLine("    switch (type) {");
        output.AppendLine("    case 0u: return std::ldexp(static_cast<float>(memory.Read8(address)), -scale);");
        output.AppendLine("    case 1u: return std::ldexp(static_cast<float>(memory.Read16(address)), -scale);");
        output.AppendLine("    case 2u: return float_from_bits(memory.Read32(address));");
        output.AppendLine("    case 4u: { const auto raw = memory.Read8(address); const int value = raw < 0x80u ? raw : static_cast<int>(raw) - 0x100; return std::ldexp(static_cast<float>(value), -scale); }");
        output.AppendLine("    case 5u: { const auto raw = memory.Read16(address); const int value = raw < 0x8000u ? raw : static_cast<int>(raw) - 0x10000; return std::ldexp(static_cast<float>(value), -scale); }");
        output.AppendLine("    default: throw std::invalid_argument(\"Unsupported GQR load type.\");");
        output.AppendLine("    }");
        output.AppendLine("}");
        output.AppendLine("template <typename T> T quantize_integer(float value, int scale) {");
        output.AppendLine("    if (!std::isfinite(value)) throw std::domain_error(\"Cannot quantize a non-finite paired-single value.\");");
        output.AppendLine("    const float scaled = std::ldexp(value, scale);");
        output.AppendLine("    const float clamped = std::clamp(scaled, static_cast<float>(std::numeric_limits<T>::min()), static_cast<float>(std::numeric_limits<T>::max()));");
        output.AppendLine("    return static_cast<T>(clamped);");
        output.AppendLine("}");
        output.AppendLine("void quantize_store(wsr::runtime::AddressSpace& memory, std::uint32_t address, std::uint32_t gqr, float value) {");
        output.AppendLine("    const std::uint32_t type = quantized_type(gqr, true);");
        output.AppendLine("    const int scale = signed_six(gqr >> 8);");
        output.AppendLine("    switch (type) {");
        output.AppendLine("    case 0u: memory.Write8( address, quantize_integer<std::uint8_t>(value, scale)); return;");
        output.AppendLine("    case 1u: memory.Write16(address, quantize_integer<std::uint16_t>(value, scale)); return;");
        output.AppendLine("    case 2u: memory.Write32(address, float_to_bits(value)); return;");
        output.AppendLine("    case 4u: memory.Write8( address, static_cast<std::uint8_t>(quantize_integer<std::int8_t>(value, scale))); return;");
        output.AppendLine("    case 5u: memory.Write16(address, static_cast<std::uint16_t>(quantize_integer<std::int16_t>(value, scale))); return;");
        output.AppendLine("    default: throw std::invalid_argument(\"Unsupported GQR store type.\");");
        output.AppendLine("    }");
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
        output.AppendLine("std::uint32_t add_with_carry_in(State& state, std::uint32_t left, std::uint32_t right, std::uint32_t carry) {");
        output.AppendLine("    const std::uint64_t result = static_cast<std::uint64_t>(left) + right + carry;");
        output.AppendLine("    state.xer = (state.xer & ~0x20000000u) | ((result >> 32) != 0u ? 0x20000000u : 0u);");
        output.AppendLine("    return static_cast<std::uint32_t>(result);");
        output.AppendLine("}");
        output.AppendLine("std::uint32_t subtract_with_carry_in(State& state, std::uint32_t left, std::uint32_t right, std::uint32_t carry) {");
        output.AppendLine("    const std::uint64_t result = static_cast<std::uint64_t>(left ^ 0xFFFFFFFFu) + right + carry;");
        output.AppendLine("    state.xer = (state.xer & ~0x20000000u) | ((result >> 32) != 0u ? 0x20000000u : 0u);");
        output.AppendLine("    return static_cast<std::uint32_t>(result);");
        output.AppendLine("}");
        output.AppendLine("void update_xer_overflow(State& state, bool overflow) {");
        output.AppendLine("    state.xer = (state.xer & ~0x40000000u) | (overflow ? 0x40000000u : 0u);");
        output.AppendLine("    if (overflow) state.xer |= 0x80000000u;");
        output.AppendLine("}");
        output.AppendLine("std::uint32_t add_with_overflow(State& state, std::uint32_t left, std::uint32_t right, std::uint32_t carry, bool recordCarry) {");
        output.AppendLine("    const std::int64_t result = static_cast<std::int64_t>(static_cast<std::int32_t>(left)) + static_cast<std::int64_t>(static_cast<std::int32_t>(right)) + carry;");
        output.AppendLine("    update_xer_overflow(state, result < std::numeric_limits<std::int32_t>::min() || result > std::numeric_limits<std::int32_t>::max());");
        output.AppendLine("    if (recordCarry) { const std::uint64_t unsignedResult = static_cast<std::uint64_t>(left) + right + carry; state.xer = (state.xer & ~0x20000000u) | ((unsignedResult >> 32) != 0u ? 0x20000000u : 0u); }");
        output.AppendLine("    return static_cast<std::uint32_t>(result);");
        output.AppendLine("}");
        output.AppendLine("std::uint32_t subtract_with_overflow(State& state, std::uint32_t left, std::uint32_t right, bool recordCarry) {");
        output.AppendLine("    const std::int64_t result = static_cast<std::int64_t>(static_cast<std::int32_t>(left)) - static_cast<std::int64_t>(static_cast<std::int32_t>(right));");
        output.AppendLine("    update_xer_overflow(state, result < std::numeric_limits<std::int32_t>::min() || result > std::numeric_limits<std::int32_t>::max());");
        output.AppendLine("    if (recordCarry) state.xer = (state.xer & ~0x20000000u) | (left >= right ? 0x20000000u : 0u);");
        output.AppendLine("    return static_cast<std::uint32_t>(result);");
        output.AppendLine("}");
        output.AppendLine("std::uint32_t multiply_with_overflow(State& state, std::uint32_t left, std::uint32_t right) {");
        output.AppendLine("    const std::int64_t result = static_cast<std::int64_t>(static_cast<std::int32_t>(left)) * static_cast<std::int32_t>(right);");
        output.AppendLine("    update_xer_overflow(state, result < std::numeric_limits<std::int32_t>::min() || result > std::numeric_limits<std::int32_t>::max());");
        output.AppendLine("    return static_cast<std::uint32_t>(result);");
        output.AppendLine("}");
        output.AppendLine("std::uint32_t negate_with_overflow(State& state, std::uint32_t value) {");
        output.AppendLine("    update_xer_overflow(state, value == 0x80000000u);");
        output.AppendLine("    return 0u - value;");
        output.AppendLine("}");
        output.AppendLine("std::uint32_t divide_signed_word(std::uint32_t dividend, std::uint32_t divisor) {");
        output.AppendLine("    const auto left = static_cast<std::int32_t>(dividend);");
        output.AppendLine("    const auto right = static_cast<std::int32_t>(divisor);");
        output.AppendLine("    if (right == 0 || (left == std::numeric_limits<std::int32_t>::min() && right == -1)) return 0u;");
        output.AppendLine("    return static_cast<std::uint32_t>(left / right);");
        output.AppendLine("}");
        output.AppendLine("std::uint32_t divide_unsigned_word(std::uint32_t dividend, std::uint32_t divisor) {");
        output.AppendLine("    return divisor == 0u ? 0u : dividend / divisor;");
        output.AppendLine("}");
        output.AppendLine("void zero_cache_block(wsr::runtime::AddressSpace& memory, std::uint32_t address) {");
        output.AppendLine("    const std::array<std::uint8_t, 32> zeroes{};");
        output.AppendLine("    memory.WriteBytes(address & ~31u, zeroes.data(), zeroes.size());");
        output.AppendLine("}");
        output.AppendLine("void load_string(State& state, std::uint32_t address, std::uint32_t target, std::uint32_t count) {");
        output.AppendLine("    for (std::uint32_t offset = 0; offset < count; ++offset) {");
        output.AppendLine("        const std::uint32_t reg = (target + offset / 4u) & 31u;");
        output.AppendLine("        const std::uint32_t lane = offset & 3u;");
        output.AppendLine("        if (lane == 0u) state.gpr[reg] = 0u;");
        output.AppendLine("        state.gpr[reg] |= static_cast<std::uint32_t>(state.runtime.Memory().Read8(address + offset)) << (24u - lane * 8u);");
        output.AppendLine("    }");
        output.AppendLine("}");
        output.AppendLine("void store_string(State& state, std::uint32_t address, std::uint32_t source, std::uint32_t count) {");
        output.AppendLine("    for (std::uint32_t offset = 0; offset < count; ++offset) {");
        output.AppendLine("        const std::uint32_t reg = (source + offset / 4u) & 31u;");
        output.AppendLine("        const std::uint32_t lane = offset & 3u;");
        output.AppendLine("        state.runtime.Memory().Write8(address + offset, static_cast<std::uint8_t>(state.gpr[reg] >> (24u - lane * 8u)));");
        output.AppendLine("    }");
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
        output.AppendLine("bool trap_condition(std::uint32_t options, std::uint32_t left, std::uint32_t signed_right, std::uint32_t unsigned_right) {");
        output.AppendLine("    const auto signed_left = static_cast<std::int32_t>(left);");
        output.AppendLine("    const auto signed_compare_right = static_cast<std::int32_t>(signed_right);");
        output.AppendLine("    return (((options & 0x10u) != 0u) && signed_left < signed_compare_right) ||");
        output.AppendLine("        (((options & 0x08u) != 0u) && signed_left > signed_compare_right) ||");
        output.AppendLine("        (((options & 0x04u) != 0u) && left == unsigned_right) ||");
        output.AppendLine("        (((options & 0x02u) != 0u) && left < unsigned_right) ||");
        output.AppendLine("        (((options & 0x01u) != 0u) && left > unsigned_right);");
        output.AppendLine("}");
        output.AppendLine();

        var textSections = executable.Sections
            .Where(section => section.IsExecutable)
            .ToArray();
        var totalInstructions = textSections.Sum(section => section.Contents.Length / sizeof(uint));
        var completedInstructions = 0;
        foreach (var section in textSections)
        {
            output.AppendLine(
                $"// WSR_SECTION_BEGIN {section.Name} {section.LoadAddress:X8} {section.Contents.Length / sizeof(uint)}");
            CompileTextSection(
                output,
                section,
                reportProgress,
                completedInstructions,
                totalInstructions);
            output.AppendLine($"// WSR_SECTION_END {section.Name}");
            completedInstructions += section.Contents.Length / sizeof(uint);
        }

        output.AppendLine("// WSR_IMAGE_BEGIN");
        CompileImageLoader(output, executable);
        output.AppendLine("// WSR_IMAGE_END");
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

    private static void CompileTextSection(
        StringBuilder output,
        DolSection section,
        Action<string>? reportProgress,
        int completedInstructions,
        int totalInstructions)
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
            var sectionInstruction = offset / sizeof(uint);
            if (sectionInstruction % 65536 == 0)
            {
                var translated = completedInstructions + sectionInstruction;
                var percent = totalInstructions == 0 ? 100 : translated * 100 / totalInstructions;
                reportProgress?.Invoke(
                    $"Translating {section.Name}: {translated:N0}/{totalInstructions:N0} instructions ({percent}%)");
            }

            var address = unchecked(section.LoadAddress + (uint)offset);
            var instruction = ReadBigEndianUInt32(instructions.Slice(offset, sizeof(uint)));
            output.AppendLine($"    case 0x{address:X8}u: {{");
            string translatedInstruction;
            try
            {
                translatedInstruction = TranslateInstruction(address, instruction);
            }
            catch (NotSupportedException)
            {
                translatedInstruction =
                    $"throw std::runtime_error(\"Unsupported PowerPC instruction 0x{instruction:X8} at 0x{address:X8}\");";
            }

            output.AppendLine($"        {translatedInstruction}");
            output.AppendLine("        return;");
            output.AppendLine("    }");
        }

        var translatedInstructions = completedInstructions + instructions.Length / sizeof(uint);
        var completionPercent = totalInstructions == 0
            ? 100
            : translatedInstructions * 100 / totalInstructions;
        reportProgress?.Invoke(
            $"Translated {translatedInstructions:N0}/{totalInstructions:N0} instructions ({completionPercent}%)");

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
        output.AppendLine("        try { execute_one(state); }");
        output.AppendLine("        catch (const std::exception& exception) {");
        output.AppendLine("            std::ostringstream context;");
        output.AppendLine("            context << exception.what() << \" (PowerPC PC 0x\" << std::hex << std::uppercase");
        output.AppendLine("                    << std::setw(8) << std::setfill('0') << state.pc << \")\";");
        output.AppendLine("            throw std::runtime_error(context.str());");
        output.AppendLine("        }");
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
            case 4:
                return TranslatePairedSingleInstruction(address, instruction);
            case 3:
                var trapImmediateOptions = (instruction >> 21) & 0x1F;
                var trapImmediateRegister = (instruction >> 16) & 0x1F;
                return $"if (trap_condition({trapImmediateOptions}u, state.gpr[{trapImmediateRegister}], 0x{SignExtend16(immediate):X8}u, 0x{immediate:X4}u)) throw std::runtime_error(\"PowerPC trap exception at 0x{address:X8}\"); state.pc = 0x{nextAddress:X8}u;";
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
            case 56:
            case 57:
            case 60:
            case 61:
                return TranslatePairedQuantizedLoadStore(address, instruction, opcode);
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

    private static string? TranslateIndexedLoadStore(uint address, uint instruction, uint extendedOpcode)
    {
        var target = (instruction >> 21) & 0x1F;
        var baseRegister = (instruction >> 16) & 0x1F;
        var indexRegister = (instruction >> 11) & 0x1F;
        var nextAddress = unchecked(address + sizeof(uint));
        var update = false;
        var load = false;
        var generalPurpose = true;
        string operation;

        switch (extendedOpcode)
        {
            case 23:
            case 55:
                load = true;
                update = extendedOpcode == 55;
                operation = $"state.gpr[{target}] = state.runtime.Memory().Read32(effective_address);";
                break;
            case 87:
            case 119:
                load = true;
                update = extendedOpcode == 119;
                operation = $"state.gpr[{target}] = state.runtime.Memory().Read8(effective_address);";
                break;
            case 279:
            case 311:
                load = true;
                update = extendedOpcode == 311;
                operation = $"state.gpr[{target}] = state.runtime.Memory().Read16(effective_address);";
                break;
            case 343:
            case 375:
                load = true;
                update = extendedOpcode == 375;
                operation = $"state.gpr[{target}] = static_cast<std::uint32_t>(static_cast<std::int32_t>(static_cast<std::int16_t>(state.runtime.Memory().Read16(effective_address))));";
                break;
            case 151:
            case 183:
                update = extendedOpcode == 183;
                operation = $"state.runtime.Memory().Write32(effective_address, state.gpr[{target}]);";
                break;
            case 215:
            case 247:
                update = extendedOpcode == 247;
                operation = $"state.runtime.Memory().Write8(effective_address, static_cast<std::uint8_t>(state.gpr[{target}]));";
                break;
            case 407:
            case 439:
                update = extendedOpcode == 439;
                operation = $"state.runtime.Memory().Write16(effective_address, static_cast<std::uint16_t>(state.gpr[{target}]));";
                break;
            case 534:
                load = true;
                operation = $"const std::uint32_t value = state.runtime.Memory().Read32(effective_address); state.gpr[{target}] = ((value & 0x000000FFu) << 24) | ((value & 0x0000FF00u) << 8) | ((value & 0x00FF0000u) >> 8) | ((value & 0xFF000000u) >> 24);";
                break;
            case 790:
                load = true;
                operation = $"const std::uint16_t value = state.runtime.Memory().Read16(effective_address); state.gpr[{target}] = static_cast<std::uint32_t>((value << 8) | (value >> 8));";
                break;
            case 662:
                operation = $"const std::uint32_t value = state.gpr[{target}]; state.runtime.Memory().Write32(effective_address, ((value & 0x000000FFu) << 24) | ((value & 0x0000FF00u) << 8) | ((value & 0x00FF0000u) >> 8) | ((value & 0xFF000000u) >> 24));";
                break;
            case 918:
                operation = $"const std::uint16_t value = static_cast<std::uint16_t>(state.gpr[{target}]); state.runtime.Memory().Write16(effective_address, static_cast<std::uint16_t>((value << 8) | (value >> 8)));";
                break;
            case 535:
            case 567:
                load = true;
                update = extendedOpcode == 567;
                generalPurpose = false;
                operation = $"state.fpr[{target}] = static_cast<double>(float_from_bits(state.runtime.Memory().Read32(effective_address)));";
                break;
            case 599:
            case 631:
                load = true;
                update = extendedOpcode == 631;
                generalPurpose = false;
                operation = $"state.fpr[{target}] = double_from_bits(state.runtime.Memory().Read64(effective_address));";
                break;
            case 663:
            case 695:
                update = extendedOpcode == 695;
                generalPurpose = false;
                operation = $"state.runtime.Memory().Write32(effective_address, float_to_bits(static_cast<float>(state.fpr[{target}])));";
                break;
            case 727:
            case 759:
                update = extendedOpcode == 759;
                generalPurpose = false;
                operation = $"state.runtime.Memory().Write64(effective_address, double_to_bits(state.fpr[{target}]));";
                break;
            case 20:
                load = true;
                operation = $"state.gpr[{target}] = state.runtime.Memory().Read32(effective_address); state.reservation_address = effective_address; state.reservation_valid = true;";
                break;
            case 150:
                operation = $"const bool reservation_matches = state.reservation_valid && state.reservation_address == effective_address; if (reservation_matches) state.runtime.Memory().Write32(effective_address, state.gpr[{target}]); set_cr_field(state, 0u, false, false, reservation_matches); state.reservation_valid = false;";
                break;
            default:
                return null;
        }

        if (update &&
            (baseRegister == 0 || (load && generalPurpose && target == baseRegister)))
        {
            throw new NotSupportedException(
                $"Invalid indexed update instruction 0x{instruction:X8} at 0x{address:X8}.");
        }

        var effectiveAddress = baseRegister == 0
            ? $"state.gpr[{indexRegister}]"
            : $"state.gpr[{baseRegister}] + state.gpr[{indexRegister}]";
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
        var recordFprf = record ? $" update_fprf(state, state.fpr[{target}]); update_cr1(state);" : string.Empty;
        var recordCr1 = record ? " update_cr1(state);" : string.Empty;

        if (opcode == 63)
        {
            if (extendedOpcode is 38 or 70)
            {
                var bitMask = $"(0x80000000u >> {target}u)";
                var update = extendedOpcode == 38
                    ? $"if (({bitMask} & 0x1FF80700u) != 0u) set_fpscr_exception(state, {bitMask}); else state.fpscr |= {bitMask};"
                    : $"state.fpscr &= ~{bitMask};";
                return $"{update} update_fpscr_summary(state);{recordCr1} state.pc = 0x{nextAddress:X8}u;";
            }

            if (extendedOpcode == 64)
            {
                var sourceField = (instruction >> 18) & 7;
                var destinationField = (instruction >> 23) & 7;
                var sourceShift = 28 - (int)sourceField * 4;
                var destinationShift = 28 - (int)destinationField * 4;
                return $"const std::uint32_t fpflags = (state.fpscr >> {sourceShift}) & 0xFu; state.fpscr &= ~((0xFu << {sourceShift}) & (0x80000000u | 0x1FF80700u)); update_fpscr_summary(state); state.cr = (state.cr & ~(0xFu << {destinationShift})) | (fpflags << {destinationShift}); state.pc = 0x{nextAddress:X8}u;";
            }

            if (extendedOpcode == 134)
            {
                var field = (instruction >> 23) & 7;
                var value = (instruction >> 12) & 0xF;
                var shift = 28 - (int)field * 4;
                return $"state.fpscr = ((state.fpscr & ~(0xFu << {shift})) | ({value}u << {shift})) & 0xFFFFF7FFu; update_fpscr_summary(state);{recordCr1} state.pc = 0x{nextAddress:X8}u;";
            }

            if (extendedOpcode == 583)
            {
                return $"state.fpr[{target}].bits = 0xFFF8000000000000ull | state.fpscr;{recordCr1} state.pc = 0x{nextAddress:X8}u;";
            }

            if (extendedOpcode == 711)
            {
                var fieldMask = (instruction >> 17) & 0xFF;
                var assignments = new StringBuilder("std::uint32_t mask = 0u; ");
                for (var field = 0; field < 8; field++)
                {
                    if ((fieldMask & (1u << field)) != 0)
                    {
                        assignments.Append($"mask |= 0xFu << {field * 4}u; ");
                    }
                }

                assignments.Append($"state.fpscr = ((state.fpscr & ~mask) | (static_cast<std::uint32_t>(state.fpr[{second}].bits) & mask)) & 0xFFFFF7FFu; ");
                assignments.Append("update_fpscr_summary(state);");
                return $"{assignments}{recordCr1} state.pc = 0x{nextAddress:X8}u;";
            }

            if (extendedOpcode is 0 or 32)
            {
                if ((instruction & 0x00200000) != 0)
                {
                    throw new NotSupportedException(
                        $"64-bit floating-point compare is not supported at 0x{address:X8}.");
                }

                return $"set_fp_cr_field(state, {(instruction >> 23) & 7}u, state.fpr[{first}], state.fpr[{second}]); state.pc = 0x{nextAddress:X8}u;";
            }

            if (extendedOpcode is 14 or 15)
            {
                var truncate = extendedOpcode == 15 ? "true" : "false";
                return $"convert_to_integer_word(state, {target}u, state.fpr[{second}], {truncate});{recordCr1} state.pc = 0x{nextAddress:X8}u;";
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
                var update = extendedOpcode == 12 ? recordFprf : recordCr1;
                return $"{unaryOrMove}{update} state.pc = 0x{nextAddress:X8}u;";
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
        var updateResult = arithmeticOpcode == 23
            ? recordCr1
            : recordFprf;

        return $"state.fpr[{target}] = {convertedResult};{updateResult} state.pc = 0x{nextAddress:X8}u;";
    }

    private static string TranslatePairedSingleInstruction(uint address, uint instruction)
    {
        var target = (instruction >> 21) & 0x1F;
        var first = (instruction >> 16) & 0x1F;
        var second = (instruction >> 11) & 0x1F;
        var third = (instruction >> 6) & 0x1F;
        var extendedOpcode = (instruction >> 1) & 0x3FF;
        var arithmeticOpcode = extendedOpcode & 0x1F;
        var record = (instruction & 1) != 0;
        var nextAddress = unchecked(address + sizeof(uint));
        var recordCr1 = record ? " update_cr1(state);" : string.Empty;

        if ((extendedOpcode & 0x1F) is 6 or 7)
        {
            return TranslatePairedQuantizedIndexed(address, instruction, extendedOpcode);
        }

        if (extendedOpcode is 0 or 32 or 64 or 96)
        {
            var lane = extendedOpcode is 64 or 96 ? 1u : 0u;
            return $"set_fp_cr_field(state, {(instruction >> 23) & 7}u, paired_lane(state, {first}u, {lane}u), paired_lane(state, {second}u, {lane}u)); state.pc = 0x{nextAddress:X8}u;";
        }

        var unaryOrMove = extendedOpcode switch
        {
            40 => $"set_paired(state, {target}u, -paired_lane(state, {second}u, 0u), -paired_lane(state, {second}u, 1u));",
            72 => $"state.fpr[{target}].bits = state.fpr[{second}].bits;",
            136 => $"set_paired(state, {target}u, -std::fabs(paired_lane(state, {second}u, 0u)), -std::fabs(paired_lane(state, {second}u, 1u)));",
            264 => $"set_paired(state, {target}u, std::fabs(paired_lane(state, {second}u, 0u)), std::fabs(paired_lane(state, {second}u, 1u)));",
            528 => $"set_paired(state, {target}u, paired_lane(state, {first}u, 0u), paired_lane(state, {second}u, 0u));",
            560 => $"set_paired(state, {target}u, paired_lane(state, {first}u, 0u), paired_lane(state, {second}u, 1u));",
            592 => $"set_paired(state, {target}u, paired_lane(state, {first}u, 1u), paired_lane(state, {second}u, 0u));",
            624 => $"set_paired(state, {target}u, paired_lane(state, {first}u, 1u), paired_lane(state, {second}u, 1u));",
            _ => null
        };
        if (unaryOrMove is not null)
        {
            return $"{unaryOrMove}{recordCr1} state.pc = 0x{nextAddress:X8}u;";
        }

        if (arithmeticOpcode == 23)
        {
            return $"const float paired_result0 = paired_lane(state, {first}u, 0u) >= -0.0f ? paired_lane(state, {third}u, 0u) : paired_lane(state, {second}u, 0u); const float paired_result1 = paired_lane(state, {first}u, 1u) >= -0.0f ? paired_lane(state, {third}u, 1u) : paired_lane(state, {second}u, 1u); set_paired(state, {target}u, paired_result0, paired_result1);{recordCr1} state.pc = 0x{nextAddress:X8}u;";
        }

        var lane0 = arithmeticOpcode switch
        {
            10 => $"paired_lane(state, {first}u, 0u) + paired_lane(state, {second}u, 1u)",
            11 => $"paired_lane(state, {third}u, 0u)",
            12 => $"paired_lane(state, {first}u, 0u) * paired_lane(state, {third}u, 0u)",
            13 => $"paired_lane(state, {first}u, 0u) * paired_lane(state, {third}u, 1u)",
            14 => $"std::fma(paired_lane(state, {first}u, 0u), paired_lane(state, {third}u, 0u), paired_lane(state, {second}u, 0u))",
            15 => $"std::fma(paired_lane(state, {first}u, 0u), paired_lane(state, {third}u, 1u), paired_lane(state, {second}u, 0u))",
            18 => $"paired_lane(state, {first}u, 0u) / paired_lane(state, {second}u, 0u)",
            20 => $"paired_lane(state, {first}u, 0u) - paired_lane(state, {second}u, 0u)",
            21 => $"paired_lane(state, {first}u, 0u) + paired_lane(state, {second}u, 0u)",
            22 => $"std::sqrt(paired_lane(state, {second}u, 0u))",
            24 => $"(1.0f / paired_lane(state, {second}u, 0u))",
            25 => $"paired_lane(state, {first}u, 0u) * paired_lane(state, {third}u, 0u)",
            26 => $"(1.0f / std::sqrt(paired_lane(state, {second}u, 0u)))",
            28 => $"std::fma(paired_lane(state, {first}u, 0u), paired_lane(state, {third}u, 0u), -paired_lane(state, {second}u, 0u))",
            29 => $"std::fma(paired_lane(state, {first}u, 0u), paired_lane(state, {third}u, 0u), paired_lane(state, {second}u, 0u))",
            30 => $"-std::fma(paired_lane(state, {first}u, 0u), paired_lane(state, {third}u, 0u), -paired_lane(state, {second}u, 0u))",
            31 => $"-std::fma(paired_lane(state, {first}u, 0u), paired_lane(state, {third}u, 0u), paired_lane(state, {second}u, 0u))",
            _ => throw new NotSupportedException(
                $"Unsupported paired-single instruction 0x{instruction:X8} at 0x{address:X8}.")
        };
        var lane1 = arithmeticOpcode switch
        {
            10 => $"paired_lane(state, {third}u, 1u)",
            11 => $"paired_lane(state, {first}u, 0u) + paired_lane(state, {second}u, 1u)",
            12 => $"paired_lane(state, {first}u, 1u) * paired_lane(state, {third}u, 0u)",
            13 => $"paired_lane(state, {first}u, 1u) * paired_lane(state, {third}u, 1u)",
            14 => $"std::fma(paired_lane(state, {first}u, 1u), paired_lane(state, {third}u, 0u), paired_lane(state, {second}u, 1u))",
            15 => $"std::fma(paired_lane(state, {first}u, 1u), paired_lane(state, {third}u, 1u), paired_lane(state, {second}u, 1u))",
            18 => $"paired_lane(state, {first}u, 1u) / paired_lane(state, {second}u, 1u)",
            20 => $"paired_lane(state, {first}u, 1u) - paired_lane(state, {second}u, 1u)",
            21 => $"paired_lane(state, {first}u, 1u) + paired_lane(state, {second}u, 1u)",
            22 => $"std::sqrt(paired_lane(state, {second}u, 1u))",
            24 => $"(1.0f / paired_lane(state, {second}u, 1u))",
            25 => $"paired_lane(state, {first}u, 1u) * paired_lane(state, {third}u, 1u)",
            26 => $"(1.0f / std::sqrt(paired_lane(state, {second}u, 1u)))",
            28 => $"std::fma(paired_lane(state, {first}u, 1u), paired_lane(state, {third}u, 1u), -paired_lane(state, {second}u, 1u))",
            29 => $"std::fma(paired_lane(state, {first}u, 1u), paired_lane(state, {third}u, 1u), paired_lane(state, {second}u, 1u))",
            30 => $"-std::fma(paired_lane(state, {first}u, 1u), paired_lane(state, {third}u, 1u), -paired_lane(state, {second}u, 1u))",
            31 => $"-std::fma(paired_lane(state, {first}u, 1u), paired_lane(state, {third}u, 1u), paired_lane(state, {second}u, 1u))",
            _ => throw new NotSupportedException(
                $"Unsupported paired-single instruction 0x{instruction:X8} at 0x{address:X8}.")
        };
        var fprfLane = arithmeticOpcode == 11 ? "paired_result1" : "paired_result0";

        return $"const float paired_result0 = {lane0}; const float paired_result1 = {lane1}; set_paired(state, {target}u, paired_result0, paired_result1); update_fprf(state, {fprfLane});{recordCr1} state.pc = 0x{nextAddress:X8}u;";
    }

    private static string TranslatePairedQuantizedLoadStore(uint address, uint instruction, uint opcode)
    {
        var target = (instruction >> 21) & 0x1F;
        var baseRegister = (instruction >> 16) & 0x1F;
        var isLoad = opcode is 56 or 57;
        var update = opcode is 57 or 61;
        var single = (instruction & 0x8000) != 0;
        var quantizationRegister = (instruction >> 12) & 7;
        var displacement = SignExtend(instruction & 0xFFF, 12);
        if (update && baseRegister == 0)
        {
            throw new NotSupportedException(
                $"Invalid paired-quantized update instruction 0x{instruction:X8} at 0x{address:X8}.");
        }

        var effectiveAddress = baseRegister == 0
            ? $"0x{unchecked((uint)displacement):X8}u"
            : $"state.gpr[{baseRegister}] + 0x{unchecked((uint)displacement):X8}u";
        return BuildPairedQuantizedLoadStore(
            address,
            target,
            quantizationRegister,
            single,
            isLoad,
            update,
            effectiveAddress,
            baseRegister);
    }

    private static string TranslatePairedQuantizedIndexed(
        uint address,
        uint instruction,
        uint extendedOpcode)
    {
        var target = (instruction >> 21) & 0x1F;
        var baseRegister = (instruction >> 16) & 0x1F;
        var indexRegister = (instruction >> 11) & 0x1F;
        var isLoad = (extendedOpcode & 0x1F) == 6;
        var update = (extendedOpcode & 0x20) != 0;
        var single = (instruction & 0x400) != 0;
        var quantizationRegister = (instruction >> 7) & 7;
        if (update && baseRegister == 0)
        {
            throw new NotSupportedException(
                $"Invalid indexed paired-quantized update instruction 0x{instruction:X8} at 0x{address:X8}.");
        }

        var effectiveAddress = baseRegister == 0
            ? $"state.gpr[{indexRegister}]"
            : $"state.gpr[{baseRegister}] + state.gpr[{indexRegister}]";
        return BuildPairedQuantizedLoadStore(
            address,
            target,
            quantizationRegister,
            single,
            isLoad,
            update,
            effectiveAddress,
            baseRegister);
    }

    private static string BuildPairedQuantizedLoadStore(
        uint address,
        uint target,
        uint quantizationRegister,
        bool single,
        bool isLoad,
        bool update,
        string effectiveAddress,
        uint baseRegister)
    {
        var nextAddress = unchecked(address + sizeof(uint));
        var updateBase = update ? $" state.gpr[{baseRegister}] = effective_address;" : string.Empty;
        var memory = "state.runtime.Memory()";
        string operation;
        if (isLoad)
        {
            operation = $"const std::uint32_t gqr = state.gqr[{quantizationRegister}u]; const float paired_result0 = dequantize_value({memory}, effective_address, gqr); float paired_result1 = 1.0f; if (!{(single ? "true" : "false")}) paired_result1 = dequantize_value({memory}, effective_address + quantized_width(gqr, false), gqr); set_paired(state, {target}u, paired_result0, paired_result1);";
        }
        else
        {
            operation = $"const std::uint32_t gqr = state.gqr[{quantizationRegister}u]; quantize_store({memory}, effective_address, gqr, paired_lane(state, {target}u, 0u)); if (!{(single ? "true" : "false")}) quantize_store({memory}, effective_address + quantized_width(gqr, true), gqr, paired_lane(state, {target}u, 1u));";
        }

        return $"const std::uint32_t effective_address = {effectiveAddress}; {operation}{updateBase} state.pc = 0x{nextAddress:X8}u;";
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

        var indexedLoadStore = TranslateIndexedLoadStore(address, instruction, extendedOpcode);
        if (indexedLoadStore is not null)
        {
            return indexedLoadStore;
        }

        if (extendedOpcode is 533 or 597 or 661 or 725)
        {
            var load = extendedOpcode is 533 or 597;
            var indexed = extendedOpcode is 533 or 661;
            var effectiveAddress = indexed
                ? (firstRegister == 0
                    ? $"state.gpr[{secondRegister}]"
                    : $"state.gpr[{firstRegister}] + state.gpr[{secondRegister}]")
                : (firstRegister == 0 ? "0u" : $"state.gpr[{firstRegister}]");
            var count = indexed
                ? "(state.xer & 0x7Fu)"
                : (secondRegister == 0 ? "32u" : $"{secondRegister}u");
            var helper = load ? "load_string" : "store_string";
            return $"const std::uint32_t effective_address = {effectiveAddress}; {helper}(state, effective_address, {targetOrSource}u, {count}); state.pc = 0x{nextAddress:X8}u;";
        }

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

        if (extendedOpcode == 4)
        {
            var options = (instruction >> 21) & 0x1F;
            return $"if (trap_condition({options}u, state.gpr[{firstRegister}], state.gpr[{secondRegister}], state.gpr[{secondRegister}])) throw std::runtime_error(\"PowerPC trap exception at 0x{address:X8}\"); state.pc = 0x{nextAddress:X8}u;";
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

        if (extendedOpcode == 595)
        {
            var segment = firstRegister & 0xF;
            return $"state.gpr[{targetOrSource}] = state.segment_registers[{segment}u]; state.pc = 0x{nextAddress:X8}u;";
        }

        if (extendedOpcode == 210)
        {
            var segment = firstRegister & 0xF;
            return $"state.segment_registers[{segment}u] = state.gpr[{targetOrSource}]; state.pc = 0x{nextAddress:X8}u;";
        }

        if (extendedOpcode == 659)
        {
            return $"state.gpr[{targetOrSource}] = state.segment_registers[state.gpr[{secondRegister}] >> 28]; state.pc = 0x{nextAddress:X8}u;";
        }

        if (extendedOpcode == 242)
        {
            return $"state.segment_registers[state.gpr[{secondRegister}] >> 28] = state.gpr[{targetOrSource}]; state.pc = 0x{nextAddress:X8}u;";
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
            124 => $"state.gpr[{firstRegister}] = ~(state.gpr[{targetOrSource}] | state.gpr[{secondRegister}]);{updateRecord} state.pc = 0x{nextAddress:X8}u;",
            412 => $"state.gpr[{firstRegister}] = state.gpr[{targetOrSource}] | ~state.gpr[{secondRegister}];{updateRecord} state.pc = 0x{nextAddress:X8}u;",
            476 => $"state.gpr[{firstRegister}] = ~(state.gpr[{targetOrSource}] & state.gpr[{secondRegister}]);{updateRecord} state.pc = 0x{nextAddress:X8}u;",
            284 => $"state.gpr[{firstRegister}] = ~(state.gpr[{targetOrSource}] ^ state.gpr[{secondRegister}]);{updateRecord} state.pc = 0x{nextAddress:X8}u;",
            316 => $"state.gpr[{firstRegister}] = state.gpr[{targetOrSource}] ^ state.gpr[{secondRegister}];{updateRecord} state.pc = 0x{nextAddress:X8}u;",
            444 => $"state.gpr[{firstRegister}] = state.gpr[{targetOrSource}] | state.gpr[{secondRegister}];{updateRecord} state.pc = 0x{nextAddress:X8}u;",
            266 => $"state.gpr[{targetOrSource}] = state.gpr[{firstRegister}] + state.gpr[{secondRegister}];{updateArithmeticRecord} state.pc = 0x{nextAddress:X8}u;",
            778 => $"state.gpr[{targetOrSource}] = add_with_overflow(state, state.gpr[{firstRegister}], state.gpr[{secondRegister}], 0u, false);{updateArithmeticRecord} state.pc = 0x{nextAddress:X8}u;",
            522 => $"state.gpr[{targetOrSource}] = add_with_overflow(state, state.gpr[{firstRegister}], state.gpr[{secondRegister}], 0u, true);{updateArithmeticRecord} state.pc = 0x{nextAddress:X8}u;",
            650 => $"state.gpr[{targetOrSource}] = add_with_overflow(state, state.gpr[{firstRegister}], state.gpr[{secondRegister}], (state.xer >> 29) & 1u, true);{updateArithmeticRecord} state.pc = 0x{nextAddress:X8}u;",
            714 => $"state.gpr[{targetOrSource}] = add_with_overflow(state, state.gpr[{firstRegister}], 0u, (state.xer >> 29) & 1u, true);{updateArithmeticRecord} state.pc = 0x{nextAddress:X8}u;",
            746 => $"state.gpr[{targetOrSource}] = add_with_overflow(state, state.gpr[{firstRegister}], 0xFFFFFFFFu, (state.xer >> 29) & 1u, true);{updateArithmeticRecord} state.pc = 0x{nextAddress:X8}u;",
            10 => $"state.gpr[{targetOrSource}] = add_with_carry(state, state.gpr[{firstRegister}], state.gpr[{secondRegister}]);{updateArithmeticRecord} state.pc = 0x{nextAddress:X8}u;",
            138 => $"state.gpr[{targetOrSource}] = add_with_carry_in(state, state.gpr[{firstRegister}], state.gpr[{secondRegister}], (state.xer >> 29) & 1u);{updateArithmeticRecord} state.pc = 0x{nextAddress:X8}u;",
            202 => $"state.gpr[{targetOrSource}] = add_with_carry_in(state, state.gpr[{firstRegister}], 0u, (state.xer >> 29) & 1u);{updateArithmeticRecord} state.pc = 0x{nextAddress:X8}u;",
            234 => $"state.gpr[{targetOrSource}] = add_with_carry_in(state, state.gpr[{firstRegister}], 0xFFFFFFFFu, (state.xer >> 29) & 1u);{updateArithmeticRecord} state.pc = 0x{nextAddress:X8}u;",
            8 => $"state.gpr[{targetOrSource}] = subtract_with_carry(state, state.gpr[{secondRegister}], state.gpr[{firstRegister}]);{updateArithmeticRecord} state.pc = 0x{nextAddress:X8}u;",
            552 => $"state.gpr[{targetOrSource}] = subtract_with_overflow(state, state.gpr[{secondRegister}], state.gpr[{firstRegister}], false);{updateArithmeticRecord} state.pc = 0x{nextAddress:X8}u;",
            520 => $"state.gpr[{targetOrSource}] = subtract_with_overflow(state, state.gpr[{secondRegister}], state.gpr[{firstRegister}], true);{updateArithmeticRecord} state.pc = 0x{nextAddress:X8}u;",
            136 => $"state.gpr[{targetOrSource}] = subtract_with_carry_in(state, state.gpr[{firstRegister}], state.gpr[{secondRegister}], (state.xer >> 29) & 1u);{updateArithmeticRecord} state.pc = 0x{nextAddress:X8}u;",
            200 => $"state.gpr[{targetOrSource}] = subtract_with_carry_in(state, state.gpr[{firstRegister}], 0u, (state.xer >> 29) & 1u);{updateArithmeticRecord} state.pc = 0x{nextAddress:X8}u;",
            232 => $"state.gpr[{targetOrSource}] = subtract_with_carry_in(state, state.gpr[{firstRegister}], 0xFFFFFFFFu, (state.xer >> 29) & 1u);{updateArithmeticRecord} state.pc = 0x{nextAddress:X8}u;",
            40 => $"state.gpr[{targetOrSource}] = state.gpr[{secondRegister}] - state.gpr[{firstRegister}];{updateArithmeticRecord} state.pc = 0x{nextAddress:X8}u;",
            104 => $"state.gpr[{targetOrSource}] = 0u - state.gpr[{firstRegister}];{updateArithmeticRecord} state.pc = 0x{nextAddress:X8}u;",
            235 => $"state.gpr[{targetOrSource}] = static_cast<std::uint32_t>(static_cast<std::int64_t>(static_cast<std::int32_t>(state.gpr[{firstRegister}])) * static_cast<std::int64_t>(static_cast<std::int32_t>(state.gpr[{secondRegister}])));{updateArithmeticRecord} state.pc = 0x{nextAddress:X8}u;",
            747 => $"state.gpr[{targetOrSource}] = multiply_with_overflow(state, state.gpr[{firstRegister}], state.gpr[{secondRegister}]);{updateArithmeticRecord} state.pc = 0x{nextAddress:X8}u;",
            616 => $"state.gpr[{targetOrSource}] = negate_with_overflow(state, state.gpr[{firstRegister}]);{updateArithmeticRecord} state.pc = 0x{nextAddress:X8}u;",
            75 => $"state.gpr[{targetOrSource}] = static_cast<std::uint32_t>((static_cast<std::int64_t>(static_cast<std::int32_t>(state.gpr[{firstRegister}])) * static_cast<std::int64_t>(static_cast<std::int32_t>(state.gpr[{secondRegister}]))) >> 32);{updateArithmeticRecord} state.pc = 0x{nextAddress:X8}u;",
            11 => $"state.gpr[{targetOrSource}] = static_cast<std::uint32_t>((static_cast<std::uint64_t>(state.gpr[{firstRegister}]) * state.gpr[{secondRegister}]) >> 32);{updateArithmeticRecord} state.pc = 0x{nextAddress:X8}u;",
            459 => $"state.gpr[{targetOrSource}] = divide_unsigned_word(state.gpr[{firstRegister}], state.gpr[{secondRegister}]);{updateArithmeticRecord} state.pc = 0x{nextAddress:X8}u;",
            491 => $"state.gpr[{targetOrSource}] = divide_signed_word(state.gpr[{firstRegister}], state.gpr[{secondRegister}]);{updateArithmeticRecord} state.pc = 0x{nextAddress:X8}u;",
            24 => $"state.gpr[{firstRegister}] = (state.gpr[{secondRegister}] & 0x20u) != 0u ? 0u : state.gpr[{targetOrSource}] << (state.gpr[{secondRegister}] & 0x1Fu);{updateRecord} state.pc = 0x{nextAddress:X8}u;",
            536 => $"state.gpr[{firstRegister}] = (state.gpr[{secondRegister}] & 0x20u) != 0u ? 0u : state.gpr[{targetOrSource}] >> (state.gpr[{secondRegister}] & 0x1Fu);{updateRecord} state.pc = 0x{nextAddress:X8}u;",
            792 => $"state.gpr[{firstRegister}] = arithmetic_shift_right(state, state.gpr[{targetOrSource}], state.gpr[{secondRegister}] & 0x3Fu);{updateRecord} state.pc = 0x{nextAddress:X8}u;",
            824 => $"state.gpr[{firstRegister}] = arithmetic_shift_right(state, state.gpr[{targetOrSource}], {secondRegister}u);{updateRecord} state.pc = 0x{nextAddress:X8}u;",
            26 => $"state.gpr[{firstRegister}] = count_leading_zeros(state.gpr[{targetOrSource}]);{updateRecord} state.pc = 0x{nextAddress:X8}u;",
            954 => $"state.gpr[{firstRegister}] = static_cast<std::uint32_t>(static_cast<std::int32_t>(static_cast<std::int8_t>(state.gpr[{targetOrSource}])));{updateRecord} state.pc = 0x{nextAddress:X8}u;",
            922 => $"state.gpr[{firstRegister}] = static_cast<std::uint32_t>(static_cast<std::int32_t>(static_cast<std::int16_t>(state.gpr[{targetOrSource}])));{updateRecord} state.pc = 0x{nextAddress:X8}u;",
            598 or 854 => $"state.pc = 0x{nextAddress:X8}u;",
            54 or 86 or 246 or 278 or 470 or 982 => $"state.pc = 0x{nextAddress:X8}u;",
            306 or 370 or 566 => $"state.pc = 0x{nextAddress:X8}u;",
            512 => $"const std::uint32_t xer = state.xer; const std::uint32_t field = ((xer >> 28) & 0xEu); const std::uint32_t shift = 28u - (({(instruction >> 23) & 7}u) * 4u); state.cr = (state.cr & ~(0xFu << shift)) | (field << shift); state.xer &= 0x1FFFFFFFu; state.pc = 0x{nextAddress:X8}u;",
            1014 => $"zero_cache_block(state.runtime.Memory(), {(firstRegister == 0 ? $"state.gpr[{secondRegister}]" : $"state.gpr[{firstRegister}] + state.gpr[{secondRegister}]")}); state.pc = 0x{nextAddress:X8}u;",
            20 => $"const std::uint32_t effective_address = state.gpr[{firstRegister}] + state.gpr[{secondRegister}]; state.gpr[{targetOrSource}] = state.runtime.Memory().Read32(effective_address); state.reservation_address = effective_address; state.reservation_valid = true; state.pc = 0x{nextAddress:X8}u;",
            150 => $"const std::uint32_t effective_address = state.gpr[{firstRegister}] + state.gpr[{secondRegister}]; const bool reservation_matches = state.reservation_valid && state.reservation_address == effective_address; if (reservation_matches) state.runtime.Memory().Write32(effective_address, state.gpr[{targetOrSource}]); set_cr_field(state, 0u, false, false, reservation_matches); state.reservation_valid = false; state.pc = 0x{nextAddress:X8}u;",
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
        var expression = spr is >= 912 and <= 919
            ? $"state.gqr[{spr - 912}u]"
            : spr switch
        {
            1 => "state.xer",
            8 => "state.lr",
            9 => "state.ctr",
            22 => "state.decrementer",
            26 => "state.srr0",
            27 => "state.srr1",
            268 => "static_cast<std::uint32_t>(state.timebase)",
            269 => "static_cast<std::uint32_t>(state.timebase >> 32)",
            287 => "0x00083214u",
            _ => $"state.spr[{spr}u]"
        };
        var nextAddress = unchecked(address + sizeof(uint));

        return $"state.gpr[{target}] = {expression}; state.pc = 0x{nextAddress:X8}u;";
    }

    private static string TranslateMoveToSpr(uint address, uint instruction, uint source)
    {
        var spr = DecodeSpr(instruction);
        var nextAddress = unchecked(address + sizeof(uint));
        if (spr == 268)
        {
            return $"state.timebase = (state.timebase & 0xFFFFFFFF00000000ull) | state.gpr[{source}]; state.pc = 0x{nextAddress:X8}u;";
        }

        if (spr == 269)
        {
            return $"state.timebase = (static_cast<std::uint64_t>(state.gpr[{source}]) << 32) | (state.timebase & 0xFFFFFFFFull); state.pc = 0x{nextAddress:X8}u;";
        }

        var destination = spr is >= 912 and <= 919
            ? $"state.gqr[{spr - 912}u]"
            : spr switch
        {
            1 => "state.xer",
            8 => "state.lr",
            9 => "state.ctr",
            22 => "state.decrementer",
            26 => "state.srr0",
            27 => "state.srr1",
            _ => $"state.spr[{spr}u]"
        };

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
