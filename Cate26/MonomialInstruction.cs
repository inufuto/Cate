namespace Inu.Cate.S2650;

internal class MonomialInstruction(Function function, int operatorId, AssignableOperand destinationOperand, Operand sourceOperand)
    : Cate.MonomialInstruction(function, operatorId, destinationOperand, sourceOperand)
{
    public override void BuildAssembly()
    {
        var negate = OperatorId == '-';
        using var reservation = ByteOperation.ReserveRegister(this, ByteRegister.R0);
        var r0 = ByteRegister.R0;
        if (DestinationOperand.Type.ByteCount == 1) {
            r0.Load(this, SourceOperand);
            r0.Operate(this, "eor", true, "255");
            if (negate) {
                r0.Operate(this, "add", true, "1");
            }
            r0.Store(this, DestinationOperand);
            return;
        }
        r0.Load(this, Compiler.LowByteOperand(SourceOperand));
        r0.Operate(this, "eor", true, "255");
        if (negate) {
            r0.Operate(this, "add", true, "1");
        }
        r0.Store(this, Compiler.LowByteOperand(DestinationOperand));
        r0.Load(this, Compiler.HighByteOperand(SourceOperand));
        r0.Operate(this, "eor", true, "255");
        if (negate) {
            r0.Operate(this, "addc", true, "0");
        }
        r0.Store(this, Compiler.HighByteOperand(DestinationOperand));
    }
}