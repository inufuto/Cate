using System.Diagnostics;
using Inu.Language;

namespace Inu.Cate;

// array[index] where the array has a fixed address, the element is one byte and the index is an unsigned byte.
// Targets that can add an index register to a fixed address access the element without calculating a pointer.
internal class ArrayElement : AssignableValue
{
    private readonly ConstantPointer array;
    private readonly Value indexValue;
    private Variable? indexVariable;

    public ArrayElement(Type type, ConstantPointer array, Value indexValue) : base(type)
    {
        Debug.Assert(array.Variable != null);
        this.array = array;
        this.indexValue = indexValue;
    }

    private Variable IndexVariable(Function function)
    {
        if (indexVariable != null) return indexVariable;
        if (indexValue is VariableValue variableValue) {
            indexVariable = variableValue.Variable;
            return indexVariable;
        }
        indexVariable = function.CreateTemporaryVariable(indexValue.Type);
        indexValue.BuildInstructions(function, indexVariable.ToAssignableOperand());
        return indexVariable;
    }

    public override bool CanAssign()
    {
        return true;
    }

    public override AssignableOperand ToAssignableOperand(Function function)
    {
        var pointerOperand = (PointerOperand)array.ToOperand();
        return new IndexedOperand(pointerOperand.Variable, pointerOperand.Offset, IndexVariable(function), Type);
    }

    public override Value? Reference(SourcePosition position)
    {
        return array.BinomialResult(position, '+', indexValue);
    }
}
