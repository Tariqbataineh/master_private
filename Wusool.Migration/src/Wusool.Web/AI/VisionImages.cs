using System.Buffers.Binary;
using System.Text;
using Wusool.Application.Catalog;
using Wusool.Infrastructure.Catalog;
namespace Wusool.Web.AI;
public static class VisionImages
{
 public static void Validate(string name,string type,byte[] b){UserMedia.Validate(name,type,b);long width=0,height=0;if(type=="image/png"){width=BinaryPrimitives.ReadUInt32BigEndian(b.AsSpan(16,4));height=BinaryPrimitives.ReadUInt32BigEndian(b.AsSpan(20,4));}else if(type=="image/jpeg"){var p=2;while(p+4<b.Length&&b[p++]==255){while(p<b.Length&&b[p]==255)p++;if(p+3>=b.Length)break;var marker=b[p++];var length=BinaryPrimitives.ReadUInt16BigEndian(b.AsSpan(p,2));if(length<2||p+length>b.Length)break;if(marker is 0xc0 or 0xc1 or 0xc2 or 0xc3 or 0xc5 or 0xc6 or 0xc7 or 0xc9 or 0xca or 0xcb or 0xcd or 0xce or 0xcf){height=BinaryPrimitives.ReadUInt16BigEndian(b.AsSpan(p+3,2));width=BinaryPrimitives.ReadUInt16BigEndian(b.AsSpan(p+5,2));break;}p+=length;}}else if(type=="image/webp"&&b.Length>=30){var chunk=Encoding.ASCII.GetString(b,12,4);if(chunk=="VP8X"){width=1+b[24]+(b[25]<<8)+(b[26]<<16);height=1+b[27]+(b[28]<<8)+(b[29]<<16);}else if(chunk=="VP8 "&&b[23]==0x9d&&b[24]==1&&b[25]==0x2a){width=BinaryPrimitives.ReadUInt16LittleEndian(b.AsSpan(26,2))&0x3fff;height=BinaryPrimitives.ReadUInt16LittleEndian(b.AsSpan(28,2))&0x3fff;}else if(chunk=="VP8L"&&b[20]==0x2f){var dimensions=BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan(21,4));width=1+(dimensions&0x3fff);height=1+((dimensions>>14)&0x3fff);}}if(width is <1 or >8192||height is <1 or >8192||width*height>24_000_000)throw new ResourceFailure(415,"IMAGE_DIMENSIONS","Image dimensions must be inspectable, at most 8192 per side and 24 megapixels.");}
}
