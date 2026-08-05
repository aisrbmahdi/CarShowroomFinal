// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
#nullable disable

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace CarShowroom.Areas.Identity.Pages.Account
{
    /// <summary>
    /// Public self-registration is disabled. Admins create users via UsersController.
    /// </summary>
    public class RegisterModel : PageModel
    {
        public IActionResult OnGet(string returnUrl = null)
        {
            return RedirectToPage("./Login");
        }

        public IActionResult OnPost(string returnUrl = null)
        {
            return RedirectToPage("./Login");
        }
    }
}
