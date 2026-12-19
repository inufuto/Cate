namespace Inu.Cate.S2650;

internal class WordShiftInstruction(Function function, int operatorId, AssignableOperand destinationOperand, Operand leftOperand, Operand rightOperand)
    : Cate.WordShiftInstruction(function, operatorId, destinationOperand, leftOperand, rightOperand)
{
    private bool IsSigned => LeftOperand.Type is IntegerType { Signed: true };
    private bool IsLeft => OperatorId == Keyword.ShiftLeft;

    protected override void ShiftConstant(int count)
    {
        if (count == 0 || count >= 16) {
            if (count == 0) {
                LoadStore(LeftOperand);
            }
            else if (IsLeft || !IsSigned) {
                LoadStore(new IntegerOperand(DestinationOperand.Type, 0));
            }
            else {
                ShiftVariable(new IntegerOperand(new IntegerType(1, false), count));
            }
            return;
        }
        var inline = IsLeft ? count is <= 3 or 8 : !IsSigned && count is <= 3 or 8;
        if (!inline) {
            ShiftVariable(new IntegerOperand(new IntegerType(1, false), count));
            return;
        }
        using var reservation = DestinationOperand.Register is WordRegister ? null : WordOperation.ReserveAnyRegister(this, WordRegister.Registers);
        var register = (WordRegister)(DestinationOperand.Register ?? reservation!.WordRegister);
        using var r0Reservation = ByteOperation.ReserveRegister(this, ByteRegister.R0);
        register.Load(this, LeftOperand);
        var high = register.HighByte.Label;
        var low = register.LowByte.Label;
        if (count == 8) {
            if (IsLeft) {
                Move(low, high);
                Clear(low);
            }
            else {
                Move(high, low);
                Clear(high);
            }
        }
        else {
            Repeat(() => ShiftOnce(high, low), count);
        }
        AddChanged(register);
        RemoveRegisterAssignment(register);
        if (!register.Equals(DestinationOperand.Register)) {
            register.Store(this, DestinationOperand);
        }
    }

    private void LoadStore(Operand source)
    {
        using var reservation = DestinationOperand.Register is WordRegister ? null : WordOperation.ReserveAnyRegister(this, WordRegister.Registers);
        var register = (WordRegister)(DestinationOperand.Register ?? reservation!.WordRegister);
        register.Load(this, source);
        if (!register.Equals(DestinationOperand.Register)) {
            register.Store(this, DestinationOperand);
        }
    }

    private void Move(string source, string destination)
    {
        ByteRegister.R0.LoadFromMemory(this, source);
        ByteRegister.R0.StoreToMemory(this, destination);
    }

    private void Clear(string destination)
    {
        ByteRegister.R0.LoadConstant(this, 0);
        ByteRegister.R0.StoreToMemory(this, destination);
    }

    private void ShiftOnce(string high, string low)
    {
        var r0 = ByteRegister.R0;
        if (IsLeft) {
            r0.LoadFromMemory(this, low);
            PslFlag.WithCarry.Reset(this);
            WriteLine("\taddz\tr0");
            r0.StoreToMemory(this, low);
            r0.LoadFromMemory(this, high);
            PslFlag.WithCarry.Set(this);
            WriteLine("\taddz\tr0");
            r0.StoreToMemory(this, high);
            return;
        }
        PslFlag.WithCarry.Set(this);
        WriteLine("\tcpsl\t1");
        r0.LoadFromMemory(this, high);
        WriteLine("\trrr,r0");
        r0.StoreToMemory(this, high);
        r0.LoadFromMemory(this, low);
        WriteLine("\trrr,r0");
        r0.StoreToMemory(this, low);
    }

    protected override void ShiftVariable(Operand counterOperand)
    {
        var functionName = IsLeft ? "cate.ShiftLeftWord" : IsSigned ? "cate.ShiftRightSignedWord" : "cate.ShiftRightWord";
        var isW0 = WordRegister.W0.Equals(DestinationOperand.Register);
        using var r0Reservation = ByteOperation.ReserveRegister(this, ByteRegister.R0);
        using var w0Reservation = isW0 ? null : WordOperation.ReserveRegister(this, WordRegister.W0);
        using (var r1Reservation = ByteOperation.ReserveRegister(this, ByteRegister.R1)) {
            ByteRegister.R1.Load(this, counterOperand);
            WordRegister.W0.Load(this, LeftOperand);
            Compiler.CallExternal(this, functionName);
            AddChanged(WordRegister.W0);
            RemoveRegisterAssignment(WordRegister.W0);
        }
        if (!isW0) {
            WordRegister.W0.Store(this, DestinationOperand);
        }
    }
}
