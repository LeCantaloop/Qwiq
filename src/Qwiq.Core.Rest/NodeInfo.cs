using System;

namespace Qwiq.Client.Rest
{
    internal class NodeInfo : INodeInfo
    {
        internal NodeInfo(string uri)
        {
            Uri = uri ?? throw new ArgumentNullException(nameof(uri));
        }

        public string Uri { get; set; }
    }
}
