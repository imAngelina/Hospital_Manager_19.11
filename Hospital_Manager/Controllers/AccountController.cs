using Data_Hospital_Manager.Entities;
using Hospital_Manager.ViewModels.User;
using HospitalManagerServices.Interfaces;
using HospitalManagerServices.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace Hospital_Manager.Controllers
{
    public class AccountController : Controller
    {
        private readonly SignInManager<User> signInManager;
        private readonly UserManager<User> userManager;
        private readonly IHospitalService hs;
        private readonly IDoctorService ds;
        private readonly IPatientService ps;
        public AccountController(SignInManager<User> signIn, UserManager<User> userManager, IHospitalService hs, IDoctorService ds, IPatientService ps)
        {
            this.signInManager = signIn;
            this.userManager = userManager;
            this.hs = hs;
            this.ds = ds;
            this.ps = ps;
        }
        [HttpGet]
        public IActionResult Login()
        {
            return View();
        }
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(LoginViewModel model)
        {
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var user = await userManager.FindByNameAsync(model.UserName);

            if (user != null && await userManager.IsInRoleAsync(user, "Doctor"))
            {
                var doctor = await ds.GetDoctorByUserIdAsync(user.Id);

                if (doctor == null || !doctor.IsAccepted)
                {
                    ModelState.AddModelError("",
                        "Вашият акаунт все още не е одобрен.");

                    return View(model);
                }
            }

            var res = await signInManager.PasswordSignInAsync(
                model.UserName,
                model.Password,
                model.RememberMe,
                lockoutOnFailure: false
                );

            if (res.Succeeded)
            {
                return RedirectToAction("Index", "Hospital");
            }
            ModelState.AddModelError("", "Invalid name or password");
            return View(model);
        }

        public IActionResult Index()
        {
            return View();
        }

        [HttpGet]
        public async Task<IActionResult> Register()
        {
            await PopulateRegisterDropdowns();
            return View();
        }
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Register(RegistrationViewModel model)
        {
            if (model.Role != "Doctor" && model.Role != "Patient") //1
            {
                ModelState.AddModelError("Role", "Изберете валидна роля.");
            }

            if (model.Role == "Doctor") //2
            {
                if (string.IsNullOrWhiteSpace(model.Specialty))
                {
                    ModelState.AddModelError("Specialty", "Въведете специалност.");
                }

                var hospitals = await hs.GetAllHospitalsAsync();

                if (!hospitals.Any(h => h.Id == model.HospitalId))
                {
                    ModelState.AddModelError("HospitalId", "Изберете болница.");
                }
            }

            if (!ModelState.IsValid)
            {
                await PopulateRegisterDropdowns();
                return View(model);
            }
            var user = new User
            {
                Id = Guid.NewGuid(),
                UserName = model.Username,
                FirstName = model.FirstName,
                LastName = model.LastName,
                Email = model.Email,
                PhoneNumber = model.PhoneNumber,
            };
            var result = await userManager.CreateAsync(user, model.Password);
            if (result.Succeeded)
            {
                var roleResult = await userManager.AddToRoleAsync(user, model.Role); //5

                if (!roleResult.Succeeded)
                {
                    throw new Exception("Role assignment failed ");
                }

                if (model.Role == "Doctor") //6
                {
                    var doctor = new Doctor
                    {
                        UserId = user.Id,
                        FirstName = model.FirstName,
                        LastName = model.LastName,
                        Email = model.Email,
                        PhoneNumber = model.PhoneNumber,
                        Specialty = model.Specialty!,
                        HospitalId = model.HospitalId!.Value,
                        IsAccepted = false
                    };
                    await ds.AddDoctorAsync(doctor);
                }
                else //7
                {
                    var patient = new Patient
                    {
                        UserId = user.Id,
                        FirstName = model.FirstName,
                        LastName = model.LastName,
                        Email = model.Email,
                        PhoneNumber = model.PhoneNumber
                    };

                    await ps.AddPatientAsync(patient);
                }


                return RedirectToAction("Login");
            }
            foreach (var item in result.Errors)
            {
                ModelState.AddModelError("", item.Description);
            }
            await PopulateRegisterDropdowns();
            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Logout()
        {
            await signInManager.SignOutAsync();
            return RedirectToAction("Login", "Account");
        }

        [AllowAnonymous]
        [HttpGet]
        public IActionResult AccessDenied()
        {
            return View();
        }


        private async Task PopulateRegisterDropdowns()
        {
            ViewBag.Hospitals = new SelectList(await hs.GetAllHospitalsAsync(), "Id", "Name");
        }
    }
}
