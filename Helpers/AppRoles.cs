namespace CarShowroom.Helpers
{
    public static class AppRoles
    {
        public const string Admin = "Admin";
        public const string Manager = "Manager";
        public const string User = "User";

        /// <summary>Can create/edit/delete cars, customers, documents.</summary>
        public const string CanManageData = Admin + "," + Manager;

        /// <summary>Any signed-in staff role.</summary>
        public const string AllStaff = Admin + "," + Manager + "," + User;

        public static readonly string[] All = { Admin, Manager, User };

        public static string GetDisplayName(string role) => role switch
        {
            Admin => "مدیر سیستم",
            Manager => "مدیر نمایشگاه",
            User => "کاربر (فقط مشاهده)",
            _ => role
        };
    }
}
