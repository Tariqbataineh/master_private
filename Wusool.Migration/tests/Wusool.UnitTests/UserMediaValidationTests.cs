using Wusool.Application.Catalog;
using Wusool.Infrastructure.Catalog;
namespace Wusool.UnitTests;
public sealed class UserMediaValidationTests
{
 static byte[] Png()=>Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR4nGNgYGD4DwABBAEAX+XDSwAAAABJRU5ErkJggg==");
 [Fact]public void ActualPngContainerPasses()=>UserMedia.Validate("صورة.png","image/png",Png());
 [Fact]public void CorruptPngCrcIsRejected(){var b=Png();b[30]^=1;Assert.Equal(415,Assert.Throws<ResourceFailure>(()=>UserMedia.Validate("image.png","image/png",b)).Status);}
 [Fact]public void PathsAndExecutableOrMismatchedContentAreRejected(){Assert.Equal(400,Assert.Throws<ResourceFailure>(()=>UserMedia.Validate("../image.png","image/png",Png())).Status);Assert.Equal(415,Assert.Throws<ResourceFailure>(()=>UserMedia.Validate("image.svg","image/svg+xml",Png())).Status);Assert.Equal(415,Assert.Throws<ResourceFailure>(()=>UserMedia.Validate("image.jpg","image/jpeg",new byte[]{255,216,255,217})).Status);}
 [Fact]public void SourceEightMiBLimitIsEnforced()=>Assert.Equal(413,Assert.Throws<ResourceFailure>(()=>UserMedia.Validate("image.png","image/png",new byte[UserMedia.MaximumBytes+1])).Status);
}
