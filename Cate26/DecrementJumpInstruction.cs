namespace Inu.Cate.S2650;

internal class DecrementJumpInstruction(Function function, AssignableOperand operand, Anchor anchor)
    : Cate.DecrementJumpInstruction(function, operand, anchor)
{
    public override void BuildAssembly()
    {
        if (Operand.Register is ByteRegister { IsAccumulator: false } register) {
            WriteJumpLine($"\tbdrr,{register.Name}\t{Anchor.Label}");
            return;
        }
        using var reservation = ByteOperation.ReserveRegister(this, ByteRegister.R0);
        ByteRegister.R0.Load(this, Operand);
        ByteRegister.R0.Operate(this, "sub", true, "1");
        ByteRegister.R0.Store(this, Operand);
        WriteJumpLine("\tbcfr,eq\t" + Anchor.Label);
    }
}