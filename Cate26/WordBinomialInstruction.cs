namespace Inu.Cate.S2650;

internal class WordBinomialInstruction(Function function, int operatorId, AssignableOperand destinationOperand, Operand leftOperand, Operand rightOperand)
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
        if (OperatorId is '+' or '-' && RightOperand is IntegerOperand integerOperand &&
            DestinationOperand.Register is WordRegister destinationRegister &&
            LeftOperand.Register is WordRegister leftRegister && destinationRegister.Equals(leftRegister)) {
            destinationRegister.Add(this, OperatorId == '+' ? integerOperand.IntegerValue : -integerOperand.IntegerValue);
            return;
        }
        var carry = OperatorId is '+' or '-';
        using var reservation = ReserveRegister(ByteRegister.R0);
        var r0 = ByteRegister.R0;
        r0.Load(this, Compiler.LowByteOperand(LeftOperand));
        r0.Operate(this, Operation, true, Compiler.LowByteOperand(RightOperand));
        r0.Store(this, Compiler.LowByteOperand(DestinationOperand));
        r0.Load(this, Compiler.HighByteOperand(LeftOperand));
        r0.Operate(this, carry ? Operation + "c" : Operation, true, Compiler.HighByteOperand(RightOperand));
        r0.Store(this, Compiler.HighByteOperand(DestinationOperand));
    }
}
