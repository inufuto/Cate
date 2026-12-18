namespace Inu.Cate.S2650;

internal class MultiplyInstruction(Function function, AssignableOperand destinationOperand, Operand leftOperand, int rightValue)
    : Cate.MultiplyInstruction(function, destinationOperand, leftOperand, rightValue)
{
    public override void BuildAssembly()
    {
        if (DestinationOperand.Type.ByteCount == 1) {
            MultiplyByte();
        }
        else {
            MultiplyWord();
        }
    }

    // Horner method: the accumulator is shifted for every bit below the top one and the multiplicand is added for every set bit.
    private IEnumerable<bool> Bits()
    {
        var top = 0;
        for (var i = 0; i < 16; i++) {
            if ((RightValue & (1 << i)) != 0) {
                top = i;
            }
        }
        for (var i = top - 1; i >= 0; i--) {
            yield return (RightValue & (1 << i)) != 0;
        }
    }

    private void MultiplyByte()
    {
        using var reservation = ByteOperation.ReserveRegister(this, ByteRegister.R0);
        var r0 = ByteRegister.R0;
        if ((RightValue & 0xFFFF) == 0) {
            r0.LoadConstant(this, 0);
        }
        else {
            r0.Load(this, LeftOperand);
            foreach (var bit in Bits()) {
                PslFlag.WithCarry.Reset(this);
                WriteLine("\taddz\tr0");
                RemoveRegisterAssignment(r0);
                if (bit) {
                    r0.Operate(this, "add", true, LeftOperand);
                }
            }
        }
        r0.Store(this, DestinationOperand);
    }

    private void MultiplyWord()
    {
        var candidates = WordRegister.Registers.Where(r => !r.Equals(LeftOperand.Register)).ToList();
        using var accumulatorReservation = WordOperation.ReserveAnyRegister(this, candidates);
        var accumulator = (WordRegister)accumulatorReservation.WordRegister;
        using var r0Reservation = ByteOperation.ReserveRegister(this, ByteRegister.R0);
        if ((RightValue & 0xFFFF) == 0) {
            accumulator.LoadConstant(this, 0);
        }
        else {
            accumulator.Load(this, LeftOperand);
            foreach (var bit in Bits()) {
                accumulator.ShiftLeftOnce(this);
                if (bit) {
                    accumulator.Operate(this, "add", true, LeftOperand);
                }
            }
        }
        accumulator.Store(this, DestinationOperand);
    }
}