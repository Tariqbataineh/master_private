# وصول (Wusool) — نسخة التسليم

## المحتويات

| المسار | شو فيه |
|---|---|
| `Wusool.Migration/src` | كود الموقع (ASP.NET Core .NET 10) |
| `Wusool.Migration/tools` | المساعد الذكي، الصوت، الدليل الداخلي، مشغّل DINOv2 |
| `Wusool.Migration/.runtime` | موديلات الذكاء الاصطناعي (Qwen، Whisper، Chatterbox، DINOv2) |
| `accessibility-detector` | خدمة تحليل الصور وملف أوزانها |
| `setup` | قوائم الحزم، حزمة llama-cpp بنسخة CUDA، أوزان التشكيل، نسخة قاعدة البيانات |

خلّي مجلد `Wusool.Migration` ومجلد `accessibility-detector` جنب بعض بنفس المكان.

## المتطلبات على الجهاز

- Windows 10/11 وكرت شاشة NVIDIA (جُرّب المشروع على 8GB VRAM) مع تعريف حديث.
- .NET 10 SDK.
- Python 3.13 مع أمر `py`.
- SQL Server (الإصدار نفسه اللي انعملت منه النسخة الاحتياطية، SQL Server 2025، أو أحدث) مع صلاحية استرجاع قاعدة بيانات.
- FFmpeg على الـ PATH.
- إنترنت وقت التجهيز الأول (تنزيل حزم Python و NuGet).

## التشغيل

من مجلد التسليم:

```powershell
powershell -ExecutionPolicy Bypass -File .\Setup.ps1
```

```powershell
powershell -ExecutionPolicy Bypass -File .\Start-Wusool.ps1
```

الموقع على `https://localhost:7270`.

- `Setup.ps1` بيسترجع القاعدة باسم `Wusool_Dev` فقط إذا ما كانت موجودة، وما بيلمس قاعدة موجودة.
- لخادم SQL باسم مختلف: أضف `-SqlServer ".\SQLEXPRESS"`.

## إعدادات سرية (مش ضمن النسخة)

هاي الخدمات بتحتاج مفاتيح خاصة فيك، تنضاف بأمر `dotnet user-secrets set` على مشروع `src/Wusool.Web`. بدونها الميزة المرتبطة فيها ما بتشتغل:

| الميزة | المفاتيح |
|---|---|
| إيميلات التسجيل | `RegistrationEmail:Host`, `Port`, `Username`, `Password`, `From`, `PublicOrigin` |
| الدفع Stripe | `Stripe:Enabled`, `Mode`, `SecretKey`, `PublishableKey`, `WebhookSecret`, `AccountId`, `PublicOrigin` |
| الدفع PIS | `PisPaymentGateway:*` |
| خرائط Google | `OutdoorMaps:Provider`, `GoogleMaps:BrowserKey`, `GoogleMaps:ServerRoutesKey` |

## قاعدة البيانات

`setup/db/Wusool_Dev.bak` نسخة كاملة من قاعدة التطوير، وفيها الحسابات والبيانات الموجودة فيها. إذا الجهة المستلمة ما لازم تشوف هاي البيانات، لا ترسل هذا الملف كما هو.

## إذا نزّلت المشروع من GitHub

GitHub ما فيه الملفات الكبيرة ولا قاعدة البيانات. انسخها من مجلد التسليم الكامل لنفس المسارات قبل `Setup.ps1`:

- `Wusool.Migration/.runtime/` (موديلات الذكاء الاصطناعي)
- `setup/wheels/` (حزمة llama-cpp بنسخة CUDA)
- `setup/db/Wusool_Dev.bak` (قاعدة البيانات)
