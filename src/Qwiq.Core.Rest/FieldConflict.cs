namespace Qwiq.Client.Rest
{
    internal class FieldConflict : IFieldConflict
    {
        internal FieldConflict(string fieldReferenceName, object? baselineValue, object? localValue, object? serverValue)
        {
            FieldReferenceName = fieldReferenceName;
            BaselineValue = baselineValue!;
            LocalValue = localValue!;
            ServerValue = serverValue!;
        }

        public object BaselineValue { get; }

        public string FieldReferenceName { get; }

        public object LocalValue { get; }

        public object ServerValue { get; }
    }
}
