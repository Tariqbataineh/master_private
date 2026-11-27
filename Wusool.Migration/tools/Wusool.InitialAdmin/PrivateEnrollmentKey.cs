using Wusool.Infrastructure.Profiles;
namespace Wusool.InitialAdmin;

public static class PrivateEnrollmentKey
{
 public static void Validate(string secret)
 {
  if(string.IsNullOrEmpty(secret)||secret.Length>256||secret.Any(c=>c is not(>='A' and <='Z') and not(>='2' and <='7')))throw new ArgumentException("Identity authenticator key must be canonical Base32.",nameof(secret));
 }
 public static void Show(string secret)
 {
  if(Console.IsInputRedirected||Console.IsOutputRedirected||Console.IsErrorRedirected)throw new InvalidOperationException("A private interactive terminal is required for enrollment.");
  Validate(secret);
  // Display only on the private alternate terminal screen. No URI, file, logger,
  // clipboard, external process or network operation is used here.
  Console.Write("\u001b[?1049h\u001b[2J\u001b[H");
  try{
   Console.WriteLine("PRIVATE — Google Authenticator: + > Enter a setup key");
   Console.WriteLine("Account: WUSOOL:"+InitialAdminInitialization.Email);
   Console.WriteLine("Setup key: "+secret);
   Console.WriteLine("Type: Time based (TOTP). SHA1 / 6 digits / 30 seconds.");
   Console.WriteLine("Never share, record or screenshot this screen.");
   Console.WriteLine("After entering the key privately, press any key to close this screen.");
   Console.ReadKey(true);
  }finally{Console.Write("\u001b[2J\u001b[H\u001b[?1049l");}
 }
}
