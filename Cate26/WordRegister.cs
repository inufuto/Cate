namespace Inu.Cate.S2650;

// A word register is a pair of bytes in the zero page. The first byte is the high byte (big endian).
internal class WordRegister : Cate.WordRegister
{
    public static readonly WordRegister W0 = new(10, "@W0", 0);
    public static readonly WordRegister W2 = new(11, "@W2", 1);
    public static readonly List<Cate.WordRegister> Registers = [W0, W2];

    private readonly MemoryByte high;
    private readonly MemoryByte low;

    private WordRegister(int id, string name, int index) : base(id, name)
    {
        high = new MemoryByte(20 + index * 2, name, 0, this);
        low = new MemoryByte(21 + index * 2, name, 1, this);
    }

    public override Cate.ByteRegister Low => low;
    public override Cate.ByteRegister High => high;

    public MemoryByte LowByte => low;
    public MemoryByte HighByte => high;

    public override bool IsOffsetInRange(int offset) => offset is >= 0 and <= 254;

    private void Changed(Instruction instruction)
    {
        instruction.AddChanged(this);
        instruction.RemoveRegisterAssignment(this);
    }

    public override void LoadConstant(Instruction instruction, string value)
    {
        string highValue, lowValue;
        if (int.TryParse(value, out var number)) {
            number &= 0xFFFF;
            highValue = (number >> 8).ToString();
            lowValue = (number & 0xFF).ToString();
        }
        else {
            highValue = $"high({value})";
            lowValue = $"low({value})";
        }
        using var reservation = ByteOperation.ReserveAnyRegister(instruction, ByteRegister.Registers);
        var register = reservation.ByteRegister;
        register.LoadConstant(instruction, highValue);
        register.StoreToMemory(instruction, high.Label);
        if (lowValue != highValue) {
            register.LoadConstant(instruction, lowValue);
        }
        register.StoreToMemory(instruction, low.Label);
        Changed(instruction);
    }

    public override void LoadFromMemory(Instruction instruction, string label)
    {
        Copy(instruction, label, label + "+1", true);
    }

    public override void StoreToMemory(Instruction instruction, string label)
    {
        Copy(instruction, label, label + "+1", false);
    }

    public override void LoadFromMemory(Instruction instruction, Variable variable, int offset)
    {
        Copy(instruction, variable.MemoryAddress(offset), variable.MemoryAddress(offset + 1), true);
        instruction.SetVariableRegister(variable, offset, this);
    }

    public override void StoreToMemory(Instruction instruction, Variable variable, int offset)
    {
        Copy(instruction, variable.MemoryAddress(offset), variable.MemoryAddress(offset + 1), false);
        instruction.SetVariableRegister(variable, offset, this);
    }

    private void Copy(Instruction instruction, string highLabel, string lowLabel, bool load)
    {
        using var reservation = ByteOperation.ReserveAnyRegister(instruction, ByteRegister.Registers);
        var register = reservation.ByteRegister;
        if (load) {
            register.LoadFromMemory(instruction, highLabel);
            register.StoreToMemory(instruction, high.Label);
            register.LoadFromMemory(instruction, lowLabel);
            register.StoreToMemory(instruction, low.Label);
            Changed(instruction);
            return;
        }
        register.LoadFromMemory(instruction, high.Label);
        register.StoreToMemory(instruction, highLabel);
        register.LoadFromMemory(instruction, low.Label);
        register.StoreToMemory(instruction, lowLabel);
    }

    public override void CopyFrom(Instruction instruction, Cate.WordRegister sourceRegister)
    {
        if (Equals(sourceRegister)) return;
        var source = (WordRegister)sourceRegister;
        using var reservation = ByteOperation.ReserveAnyRegister(instruction, ByteRegister.Registers);
        var register = reservation.ByteRegister;
        register.LoadFromMemory(instruction, source.high.Label);
        register.StoreToMemory(instruction, high.Label);
        register.LoadFromMemory(instruction, source.low.Label);
        register.StoreToMemory(instruction, low.Label);
        Changed(instruction);
    }

    public override void Exchange(Instruction instruction, Cate.WordRegister register)
    {
        var other = (WordRegister)register;
        using var firstReservation = ByteOperation.ReserveAnyRegister(instruction, ByteRegister.Registers);
        using var secondReservation = ByteOperation.ReserveAnyRegister(instruction, ByteRegister.Registers);
        var first = firstReservation.ByteRegister;
        var second = secondReservation.ByteRegister;
        foreach (var (mine, theirs) in new[] { (high, other.high), (low, other.low) }) {
            first.LoadFromMemory(instruction, mine.Label);
            second.LoadFromMemory(instruction, theirs.Label);
            first.StoreToMemory(instruction, theirs.Label);
            second.StoreToMemory(instruction, mine.Label);
        }
        Changed(instruction);
        other.Changed(instruction);
    }

    private static bool IsFar(int offset) => offset is < 0 or > 254;

    private void ViaTemporaryPointer(Instruction instruction, Cate.WordRegister pointerRegister, int offset, Action<Cate.WordRegister, int> action)
    {
        var candidates = WordOperation.Registers.Where(r => !Equals(r) && !r.Equals(pointerRegister)).ToList();
        if (candidates.Count == 0) {
            // Both word registers are in use, so the pointer itself is adjusted temporarily.
            pointerRegister.Add(instruction, offset);
            action(pointerRegister, 0);
            pointerRegister.Add(instruction, -offset);
            return;
        }
        using var reservation = WordOperation.ReserveAnyRegister(instruction, candidates);
        var temporary = reservation.WordRegister;
        temporary.CopyFrom(instruction, pointerRegister);
        if (IsFar(offset)) {
            temporary.Add(instruction, offset);
            offset = 0;
        }
        action(temporary, offset);
    }

    public override void LoadIndirect(Instruction instruction, Cate.WordRegister pointerRegister, int offset)
    {
        if (Equals(pointerRegister) || IsFar(offset)) {
            ViaTemporaryPointer(instruction, pointerRegister, offset, (p, o) => LoadIndirect(instruction, p, o));
            return;
        }
        using var reservation = ByteOperation.ReserveAnyRegister(instruction, ByteRegister.Registers);
        var register = reservation.ByteRegister;
        register.LoadIndirect(instruction, pointerRegister, offset);
        high.CopyFrom(instruction, register);
        register.LoadIndirect(instruction, pointerRegister, offset + 1);
        low.CopyFrom(instruction, register);
        Changed(instruction);
    }

    public override void StoreIndirect(Instruction instruction, Cate.WordRegister pointerRegister, int offset)
    {
        if (IsFar(offset)) {
            ViaTemporaryPointer(instruction, pointerRegister, offset, (p, o) => StoreIndirect(instruction, p, o));
            return;
        }
        using var reservation = ByteOperation.ReserveAnyRegister(instruction, ByteRegister.Registers);
        var register = reservation.ByteRegister;
        register.CopyFrom(instruction, high);
        register.StoreIndirect(instruction, pointerRegister, offset);
        register.CopyFrom(instruction, low);
        register.StoreIndirect(instruction, pointerRegister, offset + 1);
    }

    public override void LoadIndirect(Instruction instruction, Variable pointer, int offset)
    {
        if (!ByteRegister.IsMemoryPointer(instruction, pointer, offset + 1)) {
            base.LoadIndirect(instruction, pointer, offset);
            return;
        }
        using var reservation = ByteOperation.ReserveAnyRegister(instruction, ByteRegister.Registers);
        var register = reservation.ByteRegister;
        register.LoadIndirect(instruction, pointer, offset);
        high.CopyFrom(instruction, register);
        register.LoadIndirect(instruction, pointer, offset + 1);
        low.CopyFrom(instruction, register);
        Changed(instruction);
    }

    public override void StoreIndirect(Instruction instruction, Variable pointer, int offset)
    {
        if (!ByteRegister.IsMemoryPointer(instruction, pointer, offset + 1)) {
            base.StoreIndirect(instruction, pointer, offset);
            return;
        }
        using var reservation = ByteOperation.ReserveAnyRegister(instruction, ByteRegister.Registers);
        var register = reservation.ByteRegister;
        register.CopyFrom(instruction, high);
        register.StoreIndirect(instruction, pointer, offset);
        register.CopyFrom(instruction, low);
        register.StoreIndirect(instruction, pointer, offset + 1);
    }

    public override void Add(Instruction instruction, int offset)
    {
        offset &= 0xFFFF;
        if (offset == 0) return;
        using var reservation = instruction.ReserveRegister(ByteRegister.R0);
        var r0 = ByteRegister.R0;
        var lowValue = offset & 0xFF;
        var highValue = offset >> 8;
        if (lowValue != 0) {
            r0.LoadFromMemory(instruction, low.Label);
            r0.Operate(instruction, "add", true, lowValue.ToString());
            r0.StoreToMemory(instruction, low.Label);
        }
        r0.LoadFromMemory(instruction, high.Label);
        r0.Operate(instruction, lowValue != 0 ? "addc" : "add", true, highValue.ToString());
        r0.StoreToMemory(instruction, high.Label);
        Changed(instruction);
    }

    public override void Operate(Instruction instruction, string operation, bool change, Operand operand)
    {
        var carry = operation is "add" or "sub";
        var compiler = Compiler.Instance;
        using var reservation = instruction.ReserveRegister(ByteRegister.R0);
        var r0 = ByteRegister.R0;
        r0.CopyFrom(instruction, low);
        r0.Operate(instruction, operation, change, compiler.LowByteOperand(operand));
        if (change) {
            low.CopyFrom(instruction, r0);
        }
        r0.CopyFrom(instruction, high);
        r0.Operate(instruction, carry ? operation + "c" : operation, change, compiler.HighByteOperand(operand));
        if (change) {
            high.CopyFrom(instruction, r0);
            Changed(instruction);
        }
    }

    // Shifts left by one bit through r0, which the caller must have reserved.
    public void ShiftLeftOnce(Instruction instruction)
    {
        var r0 = ByteRegister.R0;
        r0.LoadFromMemory(instruction, low.Label);
        PslFlag.WithCarry.Reset(instruction);
        instruction.WriteLine("\taddz\tr0");
        r0.StoreToMemory(instruction, low.Label);
        r0.LoadFromMemory(instruction, high.Label);
        PslFlag.WithCarry.Set(instruction);
        instruction.WriteLine("\taddz\tr0");
        r0.StoreToMemory(instruction, high.Label);
        Changed(instruction);
    }

    public override void Save(Instruction instruction)
    {
        Stack.Save(instruction, "\tloda,r0\t" + high.Label, "\tloda,r0\t" + low.Label);
    }

    public override void Restore(Instruction instruction)
    {
        Stack.Restore(instruction, "\tstra,r0\t" + low.Label, "\tstra,r0\t" + high.Label);
    }

    public override void Save(StreamWriter writer, string? comment, Instruction? instruction, int tabCount)
    {
        Stack.SaveRegister(Stack.Writer(writer, comment, tabCount), this, Stack.MustKeepR0(instruction, true));
    }

    public override void Restore(StreamWriter writer, string? comment, Instruction? instruction, int tabCount)
    {
        Stack.RestoreRegister(Stack.Writer(writer, comment, tabCount), this, Stack.MustKeepR0(instruction, false));
    }
}
