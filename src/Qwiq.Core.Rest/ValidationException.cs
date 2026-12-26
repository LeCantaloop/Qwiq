using System;

namespace Qwiq.Client.Rest
{
    /// <summary>
    /// Raised when a work item cannot be saved because one or more field values break a rule.
    /// </summary>
    internal class ValidationException : InvalidOperationException
    {
        internal ValidationException(string message)
            : base(message)
        {
        }

        internal ValidationException(string message, Exception innerException)
            : base(message, innerException)
        {
        }
    }
}
