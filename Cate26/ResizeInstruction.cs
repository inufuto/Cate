namespace Inu.Cate.S2650;

internal class ResizeInstruction(
    Function function,
    AssignableOperand destinationOperand,
    IntegerType destinationType,
    Operand sourceOperand,
    IntegerType sourceType)
    : Cate.ResizeInstruction(function, destinationOperand, destinationType, sourceOperand, sourceType)
{
    protected override void Reduce()
    {
        using var reservation = ByteOperation.ReserveRegister(this, ByteRegister.R0);
        ByteRegister.R0.Load(this, Compiler.LowByteOperand(SourceOperand));
        ByteRegister.R0.Store(this, DestinationOperand);
    }

    protected override void Expand()
    {
        using var reservation = ByteOperation.ReserveRegister(this, ByteRegister.R0);
        ByteRegister.R0.Load(this, SourceOperand);
        ByteRegister.R0.Store(this, Compiler.LowByteOperand(DestinationOperand));
        ByteRegister.R0.LoadConstant(this, 0);
        ByteRegister.R0.Store(this, Compiler.HighByteOperand(DestinationOperand));
    }

    protected override void ExpandSigned()
    {
        using var reservation = ByteOperation.ReserveRegister(this, ByteRegister.R0);
        var r0 = ByteRegister.R0;
        r0.Load(this, SourceOperand);
        r0.Store(this, Compiler.LowByteOperand(DestinationOperand));
        // 0x80 -> 0xFF, otherwise 0
        r0.Operate(this, "and", true, "128");
        r0.Operate(this, "rrl", true, 1);
        r0.Operate(this, "sub", true, "1");
        r0.Operate(this, "eor", true, "255");
        r0.Store(this, Compiler.HighByteOperand(DestinationOperand));
    }
}