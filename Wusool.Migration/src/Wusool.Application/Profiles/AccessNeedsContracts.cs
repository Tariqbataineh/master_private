namespace Wusool.Application.Profiles;
public sealed record AccessNeedsInput(IReadOnlyList<string> AccessibilityNeeds,IReadOnlyList<string> RoutePreferences,string GuidanceMethod);
public static class AccessNeedCodes
{
 public static readonly string[] Needs=["wheelchair","limited-mobility","visual-support","hearing-support","simple-instructions","staff-assistance"];
 public static readonly string[] Routes=["avoid-stairs","prefer-elevator","step-free-route","wide-pathways","accessible-parking","rest-areas"];
 // Original active visits.fit mapping. These are feature requirements, not a medical suitability model.
 public static readonly IReadOnlyDictionary<string,string[]> Features=new Dictionary<string,string[]>{["wheelchair"]=["accessibleEntrance","entranceRamp","widePathways","accessibleRestroom"],["limited-mobility"]=["accessibleEntrance","elevator"],["visual-support"]=["brailleSigns","tactilePaving"],["hearing-support"]=["hearingSupport"],["simple-instructions"]=["simpleInstructions"],["staff-assistance"]=["staffAssistance"],["avoid-stairs"]=["entranceRamp","elevator"],["prefer-elevator"]=["elevator"],["step-free-route"]=["accessibleEntrance","entranceRamp"],["wide-pathways"]=["widePathways"],["accessible-parking"]=["accessibleParking"],["rest-areas"]=["restAreas"]};
 public static string Status(IEnumerable<bool?> features){var values=features.ToArray();return values.Any(v=>v==false)?"unavailable":values.Length>0&&values.All(v=>v==true)?"available":"unknown";}
}
