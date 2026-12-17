using System;

namespace NightShift.Core
{
    public enum Comparison
    {
        Always = 0,
        GreaterOrEqual,
        Greater,
        LessOrEqual,
        Less,
        Equal,
        NotEqual
    }

    /// <summary>A test against the closeness value, e.g. "closeness >= 4".</summary>
    [Serializable]
    public struct ClosenessCondition
    {
        public Comparison comparison;
        public int value;

        public ClosenessCondition(Comparison comparison, int value)
        {
            this.comparison = comparison;
            this.value = value;
        }

        public bool Evaluate(int closeness)
        {
            switch (comparison)
            {
                case Comparison.GreaterOrEqual: return closeness >= value;
                case Comparison.Greater: return closeness > value;
                case Comparison.LessOrEqual: return closeness <= value;
                case Comparison.Less: return closeness < value;
                case Comparison.Equal: return closeness == value;
                case Comparison.NotEqual: return closeness != value;
                default: return true;
            }
        }

        public static Comparison ParseOperator(string op)
        {
            switch (op)
            {
                case ">=": return Comparison.GreaterOrEqual;
                case ">": return Comparison.Greater;
                case "<=": return Comparison.LessOrEqual;
                case "<": return Comparison.Less;
                case "==": return Comparison.Equal;
                case "!=": return Comparison.NotEqual;
                default: return Comparison.Always;
            }
        }

        public override string ToString()
        {
            switch (comparison)
            {
                case Comparison.Always: return "always";
                case Comparison.GreaterOrEqual: return $"closeness >= {value}";
                case Comparison.Greater: return $"closeness > {value}";
                case Comparison.LessOrEqual: return $"closeness <= {value}";
                case Comparison.Less: return $"closeness < {value}";
                case Comparison.Equal: return $"closeness == {value}";
                default: return $"closeness != {value}";
            }
        }
    }
}
