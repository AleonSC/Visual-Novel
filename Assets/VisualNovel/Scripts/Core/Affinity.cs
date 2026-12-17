using System;
using UnityEngine;

namespace NightShift.Core
{
    /// <summary>
    /// The single "closeness" value between Maya and Dana.
    /// Choices add to it, lines/choices/routes read it.
    /// </summary>
    public class Affinity : MonoBehaviour
    {
        [SerializeField] private int closeness;
        [SerializeField] private int min = 0;
        [SerializeField] private int max = 10;

        /// <summary>(oldValue, newValue)</summary>
        public event Action<int, int> Changed;

        public int Closeness => closeness;

        public void Add(int delta) => Set(closeness + delta);

        public void Set(int value)
        {
            int old = closeness;
            closeness = Mathf.Clamp(value, min, max);
            if (old != closeness) Changed?.Invoke(old, closeness);
        }

        public void ResetValue() => Set(0);
    }
}
