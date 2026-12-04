namespace Inu.Cate.S2650;

internal class ByteBinomialInstruction(Function function, int operatorId, AssignableOperand destinationOperand, Operand leftOperand, Operand rightOperand)
    : Cate.BinomialInstruction(function, operatorId, destinationOperand, leftOperand, rightOperand)
{
    private string Operation => OperatorId switch
    {
        '|' => "ior",
        '^' => "eor",
        '&' => "and",
        '+' => "add",
        '-' => "sub",
        _ => throw new NotImplementedException()
    };

    public override void BuildAssembly()
    {
        if (IsOperatorExchangeable() && LeftOperand is IntegerOperand && RightOperand is not IntegerOperand) {
            ExchangeOperands();
        }
        var register = DestinationOperand.Register as ByteRegister;
        if (register != null && !register.IsAccumulator && IsSameRegisterVariable(LeftOperand, register) && IsDirectOperand(RightOperand)) {
            register.Operate(this, Operation, true, RightOperand);
            RemoveRegisterAssignment(register);
            return;
        }
        using var reservation = ReserveRegister(ByteRegister.R0);
        ByteRegister.R0.Load(this, LeftOperand);
        ByteRegister.R0.Operate(this, Operation, true, RightOperand);
        ByteRegister.R0.Store(this, DestinationOperand);
    }

    private bool IsSameRegisterVariable(Operand operand, ByteRegister register)
    {
        return operand is VariableOperand variableOperand && Equals(GetVariableRegister(variableOperand), register);
    }

    // The operand that can be applied to r1 or r2 directly: immediate or memory.
    private bool IsDirectOperand(Operand operand)
    {
        return operand switch
        {
            IntegerOperand or StringOperand => true,
            VariableOperand variableOperand => GetVariableRegister(variableOperand) == null,
            _ => false
        };
    }
}
