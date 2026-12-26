using System;

namespace Qwiq.Client.Rest
{
    internal class ProjectInfo : IProjectInfo
    {
        internal ProjectInfo(string uri)
        {
            Uri = uri ?? throw new ArgumentNullException(nameof(uri));
        }

        public string Uri { get; set; }
    }
}
