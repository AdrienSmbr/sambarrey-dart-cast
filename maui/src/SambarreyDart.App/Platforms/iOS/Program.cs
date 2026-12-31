using SambarreyDart.App.Services;
using UIKit;

namespace SambarreyDart.App;

public static class Program
{
    private static void Main(string[] args)
    {
        Diagnostics.Start();
        UIApplication.Main(args, null, typeof(AppDelegate));
    }
}
