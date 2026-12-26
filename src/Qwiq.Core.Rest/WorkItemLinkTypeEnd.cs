using System;
using System.Diagnostics.Contracts;


using Microsoft.TeamFoundation.WorkItemTracking.WebApi.Models;

namespace Qwiq.Client.Rest
{
    internal class WorkItemLinkTypeEnd : Qwiq.WorkItemLinkTypeEnd, IIdentifiable<int?>
    {
        internal WorkItemLinkTypeEnd(string immutableName, string name)
            : base(immutableName)
        {
            Name = string.Intern(name);
        }

        public int? Id { get; internal set; }
    }
}