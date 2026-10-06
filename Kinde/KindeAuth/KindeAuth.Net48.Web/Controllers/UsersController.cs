using KindeAuth.Net48.Web.Models;
using KindeAuth.Net48.Web.Services;
using KindeAuth.Net48.Web.Services.Kinde;
using System.Linq;
using System.Threading.Tasks;
using System.Web.Mvc;

namespace KindeAuth.Net48.Web.Controllers
{
    [Authorize(Roles = "admin")]
    public class UsersController : Controller
    {
        [HttpGet]
        public async Task<ActionResult> Index()
        {
            var users = await KindeManagementService.GetUsersAsync();

            var models = users
                .Select(u => new UserModel
                {
                    Id = u.Id,
                    Name = u.Username,
                    Email = u.Email,
                    FirstName = u.FirstName,
                    LastName = u.LastName,
                })
                .ToList();

            return View(models);
        }

        [HttpGet]
        public ActionResult Create()
        {
            var model = new CreateUserModel();

            return View(model);
        }

        [HttpPost]
        public async Task<ActionResult> Create(CreateUserModel model)
        {
            var token = await M2MTokenProvider
                .GetAccessTokenAsync();

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            // TODO: save the user via Kinde Management API...

            return RedirectToAction(nameof(Index));
        }
    }
}
