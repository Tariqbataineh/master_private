using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Wusool.Infrastructure.Catalog;
using Wusool.Infrastructure.Persistence;
using Wusool.Web.Tracking;
namespace Wusool.Web.Controllers;
[AllowAnonymous,ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
public sealed class OutdoorMapsController(WusoolDbContext db,IConfiguration config,IHostEnvironment env):Controller
{
 [HttpGet("/visitor/actions/maps/config")]
 public IActionResult Config()=>Ok(new{provider=config["OutdoorMaps:Provider"]??(env.IsDevelopment()?"OSRM":"Disabled"),browserKey=config["GoogleMaps:BrowserKey"],googleConfigured=!string.IsNullOrWhiteSpace(config["GoogleMaps:BrowserKey"]),routesConfigured=!string.IsNullOrWhiteSpace(config["GoogleMaps:ServerRoutesKey"]),development=env.IsDevelopment()});
 [HttpGet("/visitor/actions/maps/nearby")]
 public async Task<IActionResult> Nearby(double latitude,double longitude,double radiusKm=10,CancellationToken ct=default){if(!Request.Query.ContainsKey("latitude")||!Request.Query.ContainsKey("longitude")||!ModelState.IsValid||!double.IsFinite(latitude)||!double.IsFinite(longitude)||!double.IsFinite(radiusKm)||Math.Abs(latitude)>90||Math.Abs(longitude)>180||radiusKm is <.1 or >50||Request.Query.Any(q=>q.Key is not("latitude" or "longitude" or "radiusKm")||q.Value.Count!=1))return BadRequest();var delta=radiusKm/111;var lngDelta=radiusKm/(111*Math.Max(.01,Math.Cos(latitude*Math.PI/180)));var rows=await CatalogReader.Published(db).Where(b=>b.Latitude!=null&&b.Longitude!=null&&b.Latitude>=-90&&b.Latitude<=90&&b.Longitude>=-180&&b.Longitude<=180&&b.Latitude>=(decimal)(latitude-delta)&&b.Latitude<=(decimal)(latitude+delta)&&b.Longitude>=(decimal)(longitude-lngDelta)&&b.Longitude<=(decimal)(longitude+lngDelta)).OrderBy(b=>b.Id).Take(2001).Select(b=>new{b.Id,b.Name,b.Address,b.City,b.Latitude,b.Longitude}).ToListAsync(ct);if(rows.Count>2000)return StatusCode(422,new{code="NARROW_RADIUS"});return Ok(new{items=rows.Select(b=>new{b.Id,b.Name,b.Address,b.City,b.Latitude,b.Longitude,distanceMeters=OutdoorTracking.Meters(latitude,longitude,(double)b.Latitude!.Value,(double)b.Longitude!.Value)}).Where(b=>b.distanceMeters<=radiusKm*1000).OrderBy(b=>b.distanceMeters),distanceMeaning="Geodesic proximity, not road distance, accessibility or ETA."});}
}
