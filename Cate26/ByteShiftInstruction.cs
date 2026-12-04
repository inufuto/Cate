namespace Inu.Cate.S2650;

internal class ByteShiftInstruction(Function function, int operatorId, AssignableOperand destinationOperand, Operand leftOperand, Operand rightOperand)
    : Cate.ByteShiftInstruction(function, operatorId, destinationOperand, leftOperand, rightOperand)
{
    private bool IsSigned => LeftOperand.Type is IntegerType { Signed: true };

    protected override string Operation() => throw new NotImplementedException();

    protected override void ShiftConstant(int count)
    {
        using var reservation = ByteOperation.ReserveRegister(this, ByteRegister.R0);
        var r0 = ByteRegister.R0;
        r0.Load(this, LeftOperand);
        if (count == 0) {
        }
        else if (OperatorId == Keyword.ShiftLeft) {
            ShiftLeft(r0, count);
        }
        else if (!IsSigned) {
            ShiftRight(r0, count);
        }
        else {
            ShiftRightSigned(r0, count);
        }
        r0.Store(this, DestinationOperand);
    }

    private void ShiftLeft(ByteRegister r0, int count)
    {
        if (count >= 8) {
            r0.LoadConstant(this, 0);
            return;
        }
        if (count <= 4) {
            PslFlag.WithCarry.Reset(this);
            Repeat(() => WriteLine("\taddz\tr0"), count);
            return;
        }
        r0.Operate(this, "rrr", true, 8 - count);
        r0.Operate(this, "and", true, ((0xFF << count) & 0xFF).ToString());
    }

    private void Rotate(ByteRegister r0, int count)
    {
        if (count <= 4) {
            r0.Operate(this, "rrr", true, count);
        }
        else {
            r0.Operate(this, "rrl", true, 8 - count);
        }
    }

    private void ShiftRight(ByteRegister r0, int count)
    {
        if (count >= 8) {
            r0.LoadConstant(this, 0);
            return;
        }
        Rotate(r0, count);
        r0.Operate(this, "and", true, (0xFF >> count).ToString());
    }

    private void ShiftRightSigned(ByteRegister r0, int count)
    {
        if (count >= 7) {
            // sign mask: 0x80 -> 0xFF, 0 -> 0
            r0.Operate(this, "and", true, "128");
            r0.Operate(this, "rrl", true, 1);
            r0.Operate(this, "sub", true, "1");
            r0.Operate(this, "eor", true, "255");
            return;
        }
        r0.Operate(this, "eor", true, "128");
        Rotate(r0, count);
        r0.Operate(this, "and", true, (0xFF >> count).ToString());
        r0.Operate(this, "sub", true, (0x80 >> count).ToString());
    }

    protected override void ShiftVariable(Operand counterOperand)
    {
        var functionName = OperatorId == Keyword.ShiftLeft ? "cate.ShiftLeftByte"
            : IsSigned ? "cate.ShiftRightSignedByte" : "cate.ShiftRightByte";
        using (var r0Reservation = ByteOperation.ReserveRegister(this, ByteRegister.R0)) {
            using (var r1Reservation = ByteOperation.ReserveRegister(this, ByteRegister.R1)) {
                ByteRegister.R0.Load(this, LeftOperand);
                ByteRegister.R1.Load(this, counterOperand);
                Compiler.CallExternal(this, functionName);
            }
            ByteRegister.R0.Store(this, DestinationOperand);
        }
    }
}
