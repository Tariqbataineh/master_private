using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.ApplicationModels;
using Microsoft.AspNetCore.Mvc.ActionConstraints;
using Microsoft.AspNetCore.Routing;
namespace Wusool.Web.Configuration;
// Reuse existing typed commands and services; preserve their shared /api callers.
public sealed class AdminMvcRoutes:IApplicationModelConvention
{
 public void Apply(ApplicationModel model){foreach(var controller in model.Controllers)foreach(var action in controller.Actions){
  var auth=controller.Attributes.Concat(action.Attributes).OfType<AuthorizeAttribute>();if(!auth.Any(a=>(a.Roles??"").Split(',').Contains("Admin")))continue;
  foreach(var selector in action.Selectors.ToArray()){
   var template=selector.AttributeRouteModel?.Template;if(template==null||!template.StartsWith("/api/",StringComparison.Ordinal))continue;
   var methods=selector.ActionConstraints.OfType<HttpMethodActionConstraint>().SelectMany(c=>c.HttpMethods).ToArray();if(methods.Length!=1)continue;
   var method=methods[0];var route="/admin/actions/"+template[5..];if(method is "PUT" or "PATCH" or "DELETE")route+="/"+(method=="PUT"?"save":method=="PATCH"?"edit":"delete");
   var alias=new SelectorModel(selector){AttributeRouteModel=new AttributeRouteModel(selector.AttributeRouteModel!){Template=route,Name=null}};alias.ActionConstraints.Clear();foreach(var metadata in alias.EndpointMetadata.OfType<HttpMethodMetadata>().ToArray())alias.EndpointMetadata.Remove(metadata);var verb=method is "PUT" or "PATCH" or "DELETE"?"POST":method;alias.ActionConstraints.Add(new HttpMethodActionConstraint([verb]));alias.EndpointMetadata.Add(new HttpMethodMetadata([verb]));alias.EndpointMetadata.Add(new AuthorizeAttribute{Roles="Admin"});action.Selectors.Add(alias);
  }
 }}
}
