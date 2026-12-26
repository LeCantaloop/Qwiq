namespace Qwiq.Identity.Soap
{
    public static class Extensions
    {
        public static IIdentityManagementService GetIdentityManagementService(this ITeamProjectCollection teamProjectCollection)
        {
            return Rest.Extensions.GetIdentityManagementService(teamProjectCollection);
        }

        public static IIdentityManagementService GetIdentityManagementService(this IWorkItemStore workItemStore)
        {
            return Rest.Extensions.GetIdentityManagementService(workItemStore);
        }
    }
}
