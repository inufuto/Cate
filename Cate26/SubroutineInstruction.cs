namespace Inu.Cate.S2650;

internal class SubroutineInstruction(
    Function function,
    Function targetFunction,
    AssignableOperand? destinationOperand,
    List<Operand> sourceOperands)
    : Cate.SubroutineInstruction(function, targetFunction, destinationOperand, sourceOperands)
{
    protected override void Call()
    {
        WriteLine("\tbsta,un\t" + TargetFunction.Label);
        PslFlag.Forget(this);
        AddChanged(ByteRegister.R0);
        RemoveRegisterAssignment(ByteRegister.R0);
    }

    protected override void StoreParameters()
    {
        StoreParametersDirect();
    }

    protected override void StoreWord(Operand operand, string label, ParameterizableType type)
    {
        using var reservation = ByteOperation.ReserveRegister(this, ByteRegister.R0);
        ByteRegister.R0.Load(this, Compiler.HighByteOperand(operand));
        ByteRegister.R0.StoreToMemory(this, label);
        ByteRegister.R0.Load(this, Compiler.LowByteOperand(operand));
        ByteRegister.R0.StoreToMemory(this, label + "+1");
    }

    protected override List<Cate.ByteRegister> Candidates(Operand operand)
    {
        return operand switch
        {
            IndirectOperand => [ByteRegister.R0],
            _ => base.Candidates(operand)
        };
    }
}