namespace Inu.Cate.S2650;

internal class ByteOperation : Cate.ByteOperation
{
    public override List<Cate.ByteRegister> Accumulators { get; } = [ByteRegister.R0];

    public override List<Cate.ByteRegister> Registers => ByteRegister.Registers;

    public override string ToTemporaryByte(Instruction instruction, Cate.ByteRegister register)
    {
        throw new NotImplementedException();
    }
}
