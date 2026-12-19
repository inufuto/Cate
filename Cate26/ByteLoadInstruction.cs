namespace Inu.Cate.S2650;

internal class ByteLoadInstruction(Function function, AssignableOperand destinationOperand, Operand sourceOperand)
    : Cate.ByteLoadInstruction(function, destinationOperand, sourceOperand)
{
    // Indexed addressing takes its data only through r0.
    protected override List<Cate.ByteRegister> Candidates()
    {
        return SourceOperand is IndexedOperand || DestinationOperand is IndexedOperand ? [ByteRegister.R0] : base.Candidates();
    }
}
