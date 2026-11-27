using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using Wusool.Application.Profiles;
using Wusool.Infrastructure.Profiles;

namespace Wusool.UnitTests;

public sealed class CvContentTests
{
    public static byte[] Docx(bool dtd=false,bool macro=false)
    {
        using var buffer=new MemoryStream();using(var zip=new ZipArchive(buffer,ZipArchiveMode.Create,true))
        {
            void Entry(string n,string content){using var writer=new StreamWriter(zip.CreateEntry(n).Open());writer.Write(content);}
            Entry("[Content_Types].xml","<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\"><Override PartName=\"/word/document.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml\"/></Types>");
            Entry("word/document.xml",(dtd?"<!DOCTYPE document [<!ENTITY external SYSTEM 'file:///never-read'>]>":"")+"<document xmlns=\"http://schemas.openxmlformats.org/wordprocessingml/2006/main\"><body/></document>");
            if(macro)Entry("word/vbaProject.bin","not accepted");
        }return buffer.ToArray();
    }
    [Fact]
    public void AcceptsStructuredDocx_WithoutExtractingOrResolvingExternalResources()=>
        CvContent.Validate(new("cv.docx","application/vnd.openxmlformats-officedocument.wordprocessingml.document",Docx()));
    [Theory]
    [InlineData(true,false)]
    [InlineData(false,true)]
    public void RejectsDtdAndMacroContainers(bool dtd,bool macro)=>Assert.Equal(415,Assert.Throws<ProfileFailure>(()=>CvContent.Validate(new("cv.docx","application/vnd.openxmlformats-officedocument.wordprocessingml.document",Docx(dtd,macro)))).Status);
    [Fact]
    public void AcceptsBoundedCompoundWordStream_RejectsRenamedOleWithoutWordSignature()
    {
        var bytes=new byte[5632];new byte[]{0xD0,0xCF,0x11,0xE0,0xA1,0xB1,0x1A,0xE1}.CopyTo(bytes,0);
        void U(int at,uint value)=>BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(at),value);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(28),0xFFFE);BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(30),9);U(44,1);U(48,1);U(76,0);
        for(var i=0;i<512;i+=4)U(512+i,0xFFFFFFFF);U(512,0xFFFFFFFD);U(516,0xFFFFFFFE);for(var sid=2;sid<10;sid++)U(512+sid*4,sid==9?0xFFFFFFFE:(uint)(sid+1));
        Encoding.Unicode.GetBytes("WordDocument\0").CopyTo(bytes,1024);BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(1088),26);bytes[1090]=2;U(1140,2);BinaryPrimitives.WriteUInt64LittleEndian(bytes.AsSpan(1144),4096);BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(1536),0xA5EC);
        CvContent.Validate(new("cv.doc","application/msword",bytes));bytes[1536]=0;Assert.Throws<ProfileFailure>(()=>CvContent.Validate(new("cv.doc","application/msword",bytes)));
    }
    [Theory]
    [InlineData("../cv.pdf")]
    [InlineData("C:\\cv.pdf")]
    [InlineData("bad\r\nname.pdf")]
    public void RejectsUnsafeNames(string name)=>Assert.Equal(400,Assert.Throws<ProfileFailure>(()=>CvContent.Validate(new(name,"application/pdf",Encoding.ASCII.GetBytes("%PDF-1.7\n%%EOF")))).Status);
}
