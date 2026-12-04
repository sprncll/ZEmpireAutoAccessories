using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.ViewFeatures;

namespace ZEmpireAutoAccessories.Services
{
    /// <summary>
    /// The "Saved" pop-up. Every form in the app posts and then redirects,
    /// so a post that redirects without leaving an error behind is one that
    /// worked: this says so, on whatever page it lands on, without each of
    /// the hundred-odd actions having to remember to. A screen that already
    /// says something itself (TempData "Success") is left to say it.
    /// </summary>
    public sealed class SavedToast : IResultFilter
    {
        private readonly ITempDataDictionaryFactory _tempData;

        public SavedToast(ITempDataDictionaryFactory tempData) => _tempData = tempData;

        public void OnResultExecuting(ResultExecutingContext context)
        {
            var request = context.HttpContext.Request;
            if (!HttpMethods.IsPost(request.Method)) return;
            if (context.Result is not (RedirectResult or RedirectToActionResult or LocalRedirectResult or RedirectToRouteResult)) return;
            if (!context.ModelState.IsValid) return;

            var controller = context.RouteData.Values["controller"]?.ToString() ?? "";
            var action = context.RouteData.Values["action"]?.ToString() ?? "";
            if (controller.Equals("Account", StringComparison.OrdinalIgnoreCase)) return;   // signing in or out

            var temp = _tempData.GetTempData(context.HttpContext);
            if (temp.Keys.Any(k => k.EndsWith("Error", StringComparison.Ordinal) || k == "Success" || k == "SaleCompleted"))
                return;

            var (text, kind) = For(action);
            temp["Toast"] = text;
            if (kind != null) temp["ToastKind"] = kind;
        }

        public void OnResultExecuted(ResultExecutedContext context) { }

        /// <summary>What a pop-up says after an action, by the action's name.</summary>
        public static (string Text, string? Kind) For(string action)
        {
            if (action.StartsWith("Delete", StringComparison.OrdinalIgnoreCase)) return ("Deleted", "deleted");
            if (action.StartsWith("Remove", StringComparison.OrdinalIgnoreCase)) return ("Removed", "deleted");
            if (action.Equals("Create", StringComparison.OrdinalIgnoreCase)) return ("Added", null);
            if (action.Equals("SetStatus", StringComparison.OrdinalIgnoreCase)) return ("Status changed", null);
            if (action.StartsWith("Add", StringComparison.OrdinalIgnoreCase)) return ("Added", null);
            return ("Saved", null);
        }
    }
}
