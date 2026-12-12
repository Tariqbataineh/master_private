using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using Wusool.Application.Profiles;

namespace Wusool.Infrastructure.Profiles;

public static class CvContent
{
    public const int MaximumBytes=8*1024*1024;
    public static void Validate(CvUpload file)
    {
        if(file.Bytes.Length>MaximumBytes)throw new ProfileFailure(413,"FILE_TOO_LARGE","The CV exceeds 8 MiB.");
        if(file.Bytes.Length==0)throw new ProfileFailure(400,"INVALID_FILE","Choose a nonempty CV.");
        if(string.IsNullOrWhiteSpace(file.Name)||file.Name.Length>255||file.Name!=file.Name.Trim()||file.Name.Any(c=>char.IsControl(c)||"\\/:*?\"<>|".Contains(c))||file.Name is "." or "..")throw new ProfileFailure(400,"INVALID_FILE","Use a safe CV filename of at most 255 characters.");
        var ext=Path.GetExtension(file.Name).ToLowerInvariant();
        var valid=ext switch {
            ".pdf"=>file.Type=="application/pdf"&&Pdf(file.Bytes),
            ".doc"=>file.Type=="application/msword"&&Doc(file.Bytes),
            ".docx"=>file.Type=="application/vnd.openxmlformats-officedocument.wordprocessingml.document"&&Docx(file.Bytes),
            _=>false
        };
        if(!valid)throw new ProfileFailure(415,"INVALID_FILE","The extension, media type and document content must identify a PDF, DOC or DOCX CV.");
    }
    private static bool Pdf(byte[] b)=>b.Length>=12&&Encoding.ASCII.GetString(b,0,8).StartsWith("%PDF-",StringComparison.Ordinal)&&Encoding.ASCII.GetString(b,Math.Max(0,b.Length-1024),Math.Min(b.Length,1024)).Contains("%%EOF",StringComparison.Ordinal);
    private static bool Doc(byte[] b)
    {
        try
        {
            if(b.Length<512||!b.AsSpan(0,8).SequenceEqual(new byte[]{0xD0,0xCF,0x11,0xE0,0xA1,0xB1,0x1A,0xE1})||BinaryPrimitives.ReadUInt16LittleEndian(b.AsSpan(28))!=0xFFFE)return false;
            var shift=BinaryPrimitives.ReadUInt16LittleEndian(b.AsSpan(30));if(shift is not (9 or 12))return false;var sector=1<<shift;
            uint U(int at)=>BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan(at,4));
            var fatCount=U(44);if(fatCount==0||fatCount>256)return false;
            int Offset(uint sid){var value=checked((int)(sid+1)*sector);if(value<sector||value+sector>b.Length)throw new ArgumentException();return value;}
            var fatSectors=new List<uint>();for(var i=0;i<109&&fatSectors.Count<fatCount;i++)fatSectors.Add(U(76+i*4));
            var difat=U(68);var difatSeen=new HashSet<uint>();
            while(fatSectors.Count<fatCount){if(!difatSeen.Add(difat)||difatSeen.Count>32)return false;var offset=Offset(difat);for(var i=0;i<sector-4&&fatSectors.Count<fatCount;i+=4)fatSectors.Add(U(offset+i));difat=U(offset+sector-4);}
            if(fatSectors.Distinct().Count()!=fatSectors.Count)return false;
            var fat=new List<uint>();foreach(var sid in fatSectors){var offset=Offset(sid);for(var j=0;j<sector;j+=4)fat.Add(U(offset+j));}
            byte[] Stream(uint sid,ulong size){if(size>MaximumBytes)throw new ArgumentException();using var result=new MemoryStream();var seen=new HashSet<uint>();while(result.Length<(long)size){if(!seen.Add(sid)||sid>=fat.Count)throw new ArgumentException();var offset=Offset(sid);var count=(int)Math.Min(sector,(long)size-result.Length);result.Write(b,offset,count);sid=fat[(int)sid];}return result.ToArray();}
            (uint Start,ulong Size)? word=null,root=null;
            var next=U(48);var visited=new HashSet<uint>();
            while(next<0xFFFFFFFA&&visited.Add(next))
            {
                var start=Offset(next);if(next>=fat.Count)return false;
                for(var at=start;at<start+sector;at+=128){var length=BinaryPrimitives.ReadUInt16LittleEndian(b.AsSpan(at+64));if(length<2||length>64||length%2!=0)continue;var name=Encoding.Unicode.GetString(b,at,length-2);var entry=(U(at+116),BinaryPrimitives.ReadUInt64LittleEndian(b.AsSpan(at+120)));if(b[at+66]==2&&name=="WordDocument")word=entry;if(b[at+66]==5)root=entry;}
                next=fat[(int)next];
            }
            if(word is null||word.Value.Size<32)return false;
            byte[] content;
            if(word.Value.Size>=4096)content=Stream(word.Value.Start,word.Value.Size);
            else{if(root is null||BinaryPrimitives.ReadUInt16LittleEndian(b.AsSpan(32))!=6)return false;var mini=Stream(root.Value.Start,root.Value.Size);var offset=checked((int)word.Value.Start*64);if(offset<0||offset+32>mini.Length)return false;content=mini.AsSpan(offset,32).ToArray();}
            return BinaryPrimitives.ReadUInt16LittleEndian(content)==0xA5EC;
        }catch(Exception e) when(e is ArgumentException or OverflowException or IndexOutOfRangeException){return false;}
    }
    private static bool Docx(byte[] b)
    {
        try
        {
            using var zip=new ZipArchive(new MemoryStream(b),ZipArchiveMode.Read);
            if(zip.Entries.Count>1000||zip.Entries.Sum(e=>e.Length)>32L*1024*1024||zip.Entries.Any(e=>e.FullName.Contains('\\')||e.FullName.StartsWith('/')||e.FullName.Split('/').Any(s=>s=="..")||e.FullName.EndsWith("vbaProject.bin",StringComparison.OrdinalIgnoreCase)))return false;
            if(zip.Entries.Select(e=>e.FullName).Distinct(StringComparer.Ordinal).Count()!=zip.Entries.Count)return false;
            XDocument Xml(string name){var e=zip.GetEntry(name)??throw new InvalidDataException();if(e.Length>2*1024*1024)throw new InvalidDataException();using var stream=e.Open();using var reader=XmlReader.Create(stream,new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=2*1024*1024});return XDocument.Load(reader);}
            var types=Xml("[Content_Types].xml");var document=Xml("word/document.xml");
            return types.Descendants().Any(e=>e.Name.LocalName=="Override"&&(string?)e.Attribute("PartName")=="/word/document.xml"&&(string?)e.Attribute("ContentType")=="application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml")&&document.Root?.Name==XName.Get("document","http://schemas.openxmlformats.org/wordprocessingml/2006/main");
        }catch(Exception e)when(e is InvalidDataException or XmlException or IOException or ArgumentException){return false;}
    }
}
