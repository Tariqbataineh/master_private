namespace Wusool.Web.Configuration;



public static class UserPortalFrontend

{

 public static string Document(string html,string? route=null)

 {

  if(route is "/user/html/ai-accessibility-report.html" or "/user/html/analyze-surroundings.html" or "/user/html/visual-navigation-start.html" or "/user/html/navigation-guidance.html" or "/user/html/navigation-complete.html" or "/user/html/smart-recommendations.html")
   html=html.Replace("</head>","<link rel=\"stylesheet\" href=\"/user/css/user-layout.css\"></head>",StringComparison.Ordinal);
  if(route=="/user/html/service-preview.html")html=html.Replace("</head>","<script src=\"/assets/api-config.js\"></script><script src=\"/assets/service-registry.js\"></script><script src=\"/assets/http-client.js\"></script></head>",StringComparison.Ordinal);

  if(route=="/user/html/smart-recommendations.html")return html.Replace("<script src=\"/migration/frontend/ui.js\"></script>","").Replace("<script src=\"/migration/frontend/legacy-status.js\"></script>","").Replace("</body>","<script src=\"/migration/frontend/portal/vision-shell.js\"></script><script type=\"module\" src=\"/migration/frontend/portal/recommendations.js\"></script></body>");

  html=html.Replace("<head>","<head><script src=\"/migration/public/incidents.js\"></script>");

  // Source examples must not flash as real measurements while the SQL feed loads or fails.

  if(route=="/user/html/user-place-details.html"){

   html=html.Replace("Available · Verified","Unknown — no reviewed evidence").Replace("8:00 AM – 4:00 PM","Unknown").Replace("class=\"text-danger\">Closed","class=\"text-danger\">Unknown").Replace("92%","—").Replace("Entrance and pathway images were checked for potential", "No reviewed image analysis has established").Replace("Amman City Hall","Loading published branch");

  }

  if(route=="/user/html/community-reviews.html"){

   foreach(var value in new[]{"4.6","4.8","4.7","4.5","92%"})html=html.Replace("<strong>"+value+"</strong>","<strong>—</strong>",StringComparison.Ordinal);

   foreach(var value in new[]{"96","94","90"})html=html.Replace("rating-progress-"+value,"rating-progress-unverified",StringComparison.Ordinal);

   html=html.Replace("aria-label=\"4.6 out of 5 stars\"","aria-label=\"No reviews loaded\"",StringComparison.Ordinal).Replace("★★★★★","—",StringComparison.Ordinal).Replace("              Verified","              No accessibility certification",StringComparison.Ordinal).Replace("Amman Main Branch","Published community reviews",StringComparison.Ordinal).Replace("Bank · Amman · Verified accessibility information","No accessibility certification loaded",StringComparison.Ordinal).Replace("href=\"./user-place-details.html?id=1\"","href=\"./service-directory.html\"",StringComparison.Ordinal);

  }

  if(route is "/user/html/navigation-guidance.html" or "/user/html/navigation-complete.html")return html.Replace("<script src=\"/migration/frontend/ui.js\"></script>","").Replace("<script src=\"/migration/frontend/legacy-status.js\"></script>","").Replace("</body>","<script src=\"/migration/frontend/portal/vision-shell.js\"></script><script src=\"/migration/frontend/portal/journey.js\"></script></body>");

  if(route=="/user/html/visit-details.html")html=html.Replace("<script src=\"/migration/frontend/booking-tickets.js\"></script>","",StringComparison.Ordinal);

  if(route is "/user/html/ai-accessibility-report.html" or "/user/html/analyze-surroundings.html" or "/user/html/visual-navigation-start.html")return html.Replace("<script src=\"/migration/frontend/ui.js\"></script>","").Replace("<script src=\"/migration/frontend/legacy-status.js\"></script>","").Replace("</body>","<script src=\"/migration/frontend/portal/vision-shell.js\"></script><script src=\"/migration/frontend/portal/vision.js\"></script></body>");

  // Response-only replacement. Original/verified HTML and assets remain immutable.

  html=html.Replace("<script src=\"/migration/frontend/ui.js\"></script>","",StringComparison.Ordinal)

   .Replace("<script src=\"/migration/frontend/legacy-status.js\"></script>","",StringComparison.Ordinal);

  return html.Replace("</body>","<script type=\"module\" src=\"/migration/frontend/portal/legacy-entry.js\"></script></body>",StringComparison.Ordinal);

 }

}





