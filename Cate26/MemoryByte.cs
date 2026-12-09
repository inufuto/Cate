namespace Inu.Cate.S2650;

// A byte of a word register. Word registers are pairs of bytes in the zero page, big endian.
internal class MemoryByte(int id, string wordName, int offset, Cate.WordRegister owner) : Cate.ByteRegister(id, offset == 0 ? wordName : wordName + "+" + offset)
{
    public Cate.WordRegister Owner { get; } = owner;

    public override Cate.WordRegister? PairRegister => Owner;

    public string Label
    {
        get
        {
            Compiler.Instance.AddExternalName(wordName);
            return Name;
        }
    }

    public override void LoadConstant(Instruction instruction, string value)
    {
        using var reservation = ByteOperation.ReserveAnyRegister(instruction, ByteRegister.Registers);
        reservation.ByteRegister.LoadConstant(instruction, value);
        reservation.ByteRegister.StoreToMemory(instruction, Label);
        Changed(instruction);
    }

    public override void LoadFromMemory(Instruction instruction, string label)
    {
        using var reservation = ByteOperation.ReserveAnyRegister(instruction, ByteRegister.Registers);
        reservation.ByteRegister.LoadFromMemory(instruction, label);
        reservation.ByteRegister.StoreToMemory(instruction, Label);
        Changed(instruction);
    }

    public override void StoreToMemory(Instruction instruction, string label)
    {
        using var reservation = ByteOperation.ReserveAnyRegister(instruction, ByteRegister.Registers);
        reservation.ByteRegister.LoadFromMemory(instruction, Label);
        reservation.ByteRegister.StoreToMemory(instruction, label);
    }

    private void Changed(Instruction instruction)
    {
        instruction.AddChanged(this);
        instruction.RemoveRegisterAssignment(this);
    }

    public override void CopyFrom(Instruction instruction, Cate.ByteRegister sourceRegister)
    {
        if (Equals(sourceRegister)) return;
        switch (sourceRegister) {
            case MemoryByte memoryByte:
                LoadFromMemory(instruction, memoryByte.Label);
                return;
            case ByteRegister register:
                register.StoreToMemory(instruction, Label);
                Changed(instruction);
                return;
        }
        throw new NotImplementedException();
    }

    public override void LoadIndirect(Instruction instruction, Cate.WordRegister pointerRegister, int offset)
    {
        using var reservation = ByteOperation.ReserveAnyRegister(instruction, ByteRegister.Registers);
        reservation.ByteRegister.LoadIndirect(instruction, pointerRegister, offset);
        reservation.ByteRegister.StoreToMemory(instruction, Label);
        Changed(instruction);
    }

    public override void StoreIndirect(Instruction instruction, Cate.WordRegister pointerRegister, int offset)
    {
        using var reservation = ByteOperation.ReserveAnyRegister(instruction, ByteRegister.Registers);
        reservation.ByteRegister.LoadFromMemory(instruction, Label);
        reservation.ByteRegister.StoreIndirect(instruction, pointerRegister, offset);
    }

    public override void LoadIndirect(Instruction instruction, Variable pointer, int offset)
    {
        using var reservation = ByteOperation.ReserveAnyRegister(instruction, ByteRegister.Registers);
        reservation.ByteRegister.LoadIndirect(instruction, pointer, offset);
        reservation.ByteRegister.StoreToMemory(instruction, Label);
        Changed(instruction);
    }

    public override void StoreIndirect(Instruction instruction, Variable pointer, int offset)
    {
        using var reservation = ByteOperation.ReserveAnyRegister(instruction, ByteRegister.Registers);
        reservation.ByteRegister.LoadFromMemory(instruction, Label);
        reservation.ByteRegister.StoreIndirect(instruction, pointer, offset);
    }

    public override void Operate(Instruction instruction, string operation, bool change, int count)
    {
        ViaAccumulator(instruction, change, r => r.Operate(instruction, operation, change, count));
    }

    public override void Operate(Instruction instruction, string operation, bool change, Operand operand)
    {
        ViaAccumulator(instruction, change, r => r.Operate(instruction, operation, change, operand));
    }

    public override void Operate(Instruction instruction, string operation, bool change, string operand)
    {
        ViaAccumulator(instruction, change, r => r.Operate(instruction, operation, change, operand));
    }

    private void ViaAccumulator(Instruction instruction, bool change, Action<ByteRegister> action)
    {
        using var reservation = instruction.ReserveRegister(ByteRegister.R0);
        ByteRegister.R0.LoadFromMemory(instruction, Label);
        action(ByteRegister.R0);
        if (change) {
            ByteRegister.R0.StoreToMemory(instruction, Label);
            Changed(instruction);
        }
    }

    public override void Save(Instruction instruction)
    {
        Stack.Save(instruction, "\tloda,r0\t" + Label);
    }

    public override void Restore(Instruction instruction)
    {
        Stack.Restore(instruction, "\tstra,r0\t" + Label);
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
