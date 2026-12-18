namespace Inu.Cate.S2650;

// A bit of the program status lower byte, tracked as a pseudo register whose constant is 0 or 1.
// Unknown at function entry and after every call.
internal class PslFlag(int id, string name, int value) : Register(id, 1, name)
{
    public static readonly PslFlag WithCarry = new(30, "wc", 0x08);
    public static readonly PslFlag Compare = new(31, "com", 0x02);

    public readonly int Value = value;

    public void Set(Instruction instruction)
    {
        if (instruction.IsConstantAssigned(this, 1)) return;
        instruction.WriteLine("\tppsl\t" + Value);
        instruction.SetRegisterConstant(this, 1);
    }

    public void Reset(Instruction instruction)
    {
        if (instruction.IsConstantAssigned(this, 0)) return;
        instruction.WriteLine("\tcpsl\t" + Value);
        instruction.SetRegisterConstant(this, 0);
    }

    public static void Forget(Instruction instruction)
    {
        instruction.RemoveRegisterAssignment(WithCarry);
        instruction.RemoveRegisterAssignment(Compare);
    }

    public override void Save(StreamWriter writer, string? comment, Instruction? instruction, int tabCount) { }

    public override void Restore(StreamWriter writer, string? comment, Instruction? instruction, int tabCount) { }

    public override void Save(Instruction instruction) { }

    public override void Restore(Instruction instruction) { }

    public override void LoadConstant(Instruction instruction, string value) => throw new NotImplementedException();

    public override void LoadFromMemory(Instruction instruction, string label) => throw new NotImplementedException();

    public override void StoreToMemory(Instruction instruction, string label) => throw new NotImplementedException();

    public override void LoadIndirect(Instruction instruction, Cate.WordRegister pointerRegister, int offset) => throw new NotImplementedException();

    public override void StoreIndirect(Instruction instruction, Cate.WordRegister pointerRegister, int offset) => throw new NotImplementedException();
}
