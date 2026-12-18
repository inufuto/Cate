using Inu.Language;

namespace Inu.Cate.S2650;

public class Program
{
    public static int Main(string[] args)
    {
        return new Compiler().Main(new NormalArgument(args));
    }
}