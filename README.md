<div align="center">

<img src="https://capsule-render.vercel.app/api?type=waving&color=0:0B2545,100:14B8A6&height=220&section=header&text=Wusool&fontSize=72&fontColor=ffffff&animation=fadeIn&desc=Know%20before%20you%20go&descSize=20&descAlignY=62" alt="Wusool" width="100%"/>

# ♿ وصول | Wusool

### The accessibility platform that answers the question before the trip:<br/>**"Can I actually get in?"**

![.NET](https://img.shields.io/badge/.NET_10-512BD4?style=for-the-badge&logo=dotnet&logoColor=white)
![C#](https://img.shields.io/badge/C%23-239120?style=for-the-badge&logo=csharp&logoColor=white)
![SQL Server](https://img.shields.io/badge/SQL_Server-CC2927?style=for-the-badge&logo=microsoftsqlserver&logoColor=white)
![JavaScript](https://img.shields.io/badge/JavaScript-F7DF1E?style=for-the-badge&logo=javascript&logoColor=black)
![Python](https://img.shields.io/badge/Python_AI-3776AB?style=for-the-badge&logo=python&logoColor=white)

![Arabic & English](https://img.shields.io/badge/العربية_+_English-RTL_ready-14B8A6?style=flat-square)
![Pages](https://img.shields.io/badge/Pages-94-0B2545?style=flat-square)
![Portals](https://img.shields.io/badge/Portals-4-0F766E?style=flat-square)
![Voice](https://img.shields.io/badge/Voice_assistant-runs_locally-7C3AED?style=flat-square)

[Features](#-features) • [Portals](#-four-portals) • [Architecture](#%EF%B8%8F-architecture) • [Quick start](#-quick-start) • [بالعربي](#-بالعربي)

</div>

---

## 🎯 The problem

A map tells you **where** a place is. It does not tell you whether there is a ramp, a lift, an accessible restroom, or someone ready to help when you arrive.

**Wusool does.** Verified accessibility information, booking, live arrival tracking and a voice assistant, in one platform.

```text
🔍 Discover  →  ♿ Check access  →  📅 Book  →  📍 Travel  →  🎫 Check in  →  ⭐ Review
```

## ✨ Features

<table>
<tr>
<td width="50%" valign="top">

### 🗺️ Accessibility map
Branches with accessibility scores, features, photos and nearby search.

### 📅 Smart visits
Booking, rescheduling, progress timeline and **QR pass** check-in.

### 📍 Live tracking
Opt-in location sharing with branch staff, with road route and ETA.

### 🎙️ Voice assistant
Talk to it in Arabic. Speech, LLM and voice run **on your own GPU**.

</td>
<td width="50%" valign="top">

### 🤖 AI branch review
Photo-based accessibility insight before a branch goes live.

### 🧭 Indoor guide
Camera-based directions inside supported branches.

### 💼 Inclusive recruitment
Vacancies, applications, exams, interviews and offers.

### 🌗 Accessible by design
Arabic and English, RTL, light and dark modes, personal preferences.

</td>
</tr>
</table>

## 👥 Four portals

| Portal | Pages | What happens there |
|:---|:---:|:---|
| 🌍 **Public** | 14 | Discover places and create an account |
| 🧑‍🦽 **User** | 24 | Explore, book, visit and review |
| 🏢 **Organization** | 30 | Manage branches, visitors, hiring and subscription |
| 🛡️ **Admin** | 26 | Approve, secure, report and monitor |

## 🏗️ Architecture

```mermaid
flowchart TB
    U([👤 Visitors · Organizations · Admins]) --> WEB
    subgraph APP[Clean layered solution]
        WEB[Wusool.Web<br/>MVC · Razor · APIs] --> APPL[Application]
        APPL --> DOM[Domain]
        WEB --> INF[Infrastructure<br/>Identity · EF Core · Payments]
        INF --> APPL
    end
    INF --> DB[(SQL Server)]
    WEB <-. SignalR live updates .-> U
    WEB --> VOICE[🎙️ Assistant<br/>Whisper · llama.cpp · Chatterbox]
    WEB --> VISION[👁️ Vision & indoor guide<br/>Python · DINOv2]
```

<details>
<summary><b>📂 Project structure</b></summary>

```text
Wusool.Migration/
├── src/
│   ├── Wusool.Domain/          # Core entities and rules
│   ├── Wusool.Application/     # Use cases and contracts
│   ├── Wusool.Infrastructure/  # Data, identity, storage, payments
│   └── Wusool.Web/             # Web app, APIs, static assets
└── tools/
    ├── wusool-assistant/       # Voice and text assistant
    ├── wusool-voice/           # Voice tooling
    ├── orange-irbid-guide/     # Indoor guide
    ├── Wusool.Dinov2Runner/    # Image recognition
    └── Wusool.InitialAdmin/    # One-time admin setup
```

</details>

## ⚡ Quick start

> [!IMPORTANT]
> You need the **.NET 10 SDK** and a **SQL Server** instance with the Wusool database. The app does not create the schema.

```bash
git clone <repository-url>
cd <repository-folder>/Wusool.Migration

dotnet user-secrets set "ConnectionStrings:Wusool" "<your-connection-string>" --project src/Wusool.Web
dotnet run --project src/Wusool.Web --launch-profile https
```

Open **https://localhost:7270** 🎉

<details>
<summary><b>🎙️ Run the voice assistant (optional, NVIDIA GPU)</b></summary>

Create a CUDA environment in `Wusool.Migration/.runtime/wusool-stt` from `tools/wusool-assistant/requirements.txt`, add your models (not included), then:

```bat
Wusool.Migration\tools\wusool-assistant\Start-Assistant.bat
```

</details>

<details>
<summary><b>🔌 Optional integrations</b></summary>

| Setting | Enables |
|---|---|
| `GoogleMaps:BrowserKey` | Google Maps (falls back to OpenStreetMap) |
| `GoogleMaps:ServerRoutesKey` | Road routes and ETA |
| Stripe sandbox keys | Subscription checkout |
| SMTP settings | Account and verification email |

</details>

## 🔐 Security

✅ Role and permission based access  ✅ MFA for administrators  ✅ Antiforgery protection  ✅ Strict Content Security Policy  ✅ Location shared only with consent

## 🇯🇴 بالعربي

<div dir="rtl">

**وصول** منصة أردنية تساعد الأشخاص ذوي الإعاقة يعرفوا قبل ما يطلعوا من البيت إذا المكان مهيأ إلهم.
بتقدر تدوّر على الفروع، تشوف تسهيلات الوصول وصورها، تحجز موعد، تشارك موقعك وإنت بالطريق، وتسأل المساعد بصوتك.

</div>

---

<div align="center">

### كل باب لازم ينفتح للكل 💚

<img src="https://capsule-render.vercel.app/api?type=waving&color=0:14B8A6,100:0B2545&height=120&section=footer" width="100%" alt=""/>

</div>
