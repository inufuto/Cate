namespace Inu.Cate.S2650;

internal class WordLoadInstruction(Function function, AssignableOperand destinationOperand, Operand sourceOperand)
    : Cate.WordLoadInstruction(function, destinationOperand, sourceOperand)
{
    public override void BuildAssembly()
    {
        if (
            DestinationOperand.SameStorage(SourceOperand) &&
            DestinationOperand.Type.ByteCount == SourceOperand.Type.ByteCount
        ) {
            return;
        }
        if (DestinationOperand.Register is WordRegister || SourceOperand.Register is WordRegister ||
            SourceOperand is not (IntegerOperand or PointerOperand or VariableOperand or IndirectOperand)) {
            base.BuildAssembly();
            return;
        }
        // memory to memory and constant to memory are copied byte by byte through r0
        using var reservation = ReserveRegister(ByteRegister.R0);
        ByteRegister.R0.Load(this, Compiler.HighByteOperand(SourceOperand));
        ByteRegister.R0.Store(this, Compiler.HighByteOperand(DestinationOperand));
        ByteRegister.R0.Load(this, Compiler.LowByteOperand(SourceOperand));
        ByteRegister.R0.Store(this, Compiler.LowByteOperand(DestinationOperand));
    }
}
