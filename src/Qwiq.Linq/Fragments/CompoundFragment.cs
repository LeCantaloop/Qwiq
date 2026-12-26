using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Qwiq.Linq.Fragments
{
    internal class CompoundFragment : IFragment
    {
        private Queue<IFragment> Fragments { get; set; }

        public CompoundFragment(Queue<IFragment> fragments)
        {
            Fragments = fragments;
        }

        public string Get(Type? queryType)
        {
            var retVal = new StringBuilder();
            while (Fragments.Count > 0)
            {
                var current = Fragments.Dequeue();
                retVal.Append(current.Get(queryType));
            }

            return retVal.ToString();
        }

        public bool IsValid()
        {
            return Fragments.All(fragment => fragment.IsValid());
        }
    }
}

