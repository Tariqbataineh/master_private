using Wusool.Application.Catalog;
using Wusool.Domain.Catalog;
using Wusool.Infrastructure.Catalog;

namespace Wusool.UnitTests;

public sealed class BookingRulesTests
{
    [Theory]
    [InlineData("2026-02-30","10:00")]
    [InlineData("2026-10-31","24:00")]
    [InlineData("2026-10-31","9:00")]
    [InlineData("31/10/2026","09:00")]
    public void Appointment_RejectsNonCanonicalOrImpossibleLocalValues(string date,string time)=>Assert.Throws<ResourceFailure>(()=>Bookings.Appointment(date,time));
    [Fact]
    public void Appointment_UsesJordanTimeZoneInsteadOfMachineLocalTime()
    {var value=Bookings.Appointment("2026-10-31","12:00");Assert.Equal(new DateTimeOffset(2026,10,31,9,0,0,TimeSpan.Zero),value);}
    [Fact]
    public void EntireAppointmentAndBuffer_MustFitASinglePeriod_AndExplicitClosuresWin()
    {
        var date=new DateOnly(2026,11,1);var plan=new OperatingSchedule();plan.Week.Add(new(){Day=0,IsOpen=true,Periods=[new(){OpenMinute=540,CloseMinute=720},new(){OpenMinute=780,CloseMinute=960}]});
        Assert.True(Bookings.Allows(plan,date,690,30));Assert.False(Bookings.Allows(plan,date,690,35));Assert.False(Bookings.Allows(plan,date,720,30));Assert.False(Bookings.Allows(plan,date.AddDays(1),600,30));
        plan.SpecialDays.Add(new(){Date=date,IsClosed=false,Periods=[new(){OpenMinute=600,CloseMinute=660}]});Assert.False(Bookings.Allows(plan,date,540,30));Assert.True(Bookings.Allows(plan,date,600,30));
        plan.Closures.Add(new(){Date=date});Assert.False(Bookings.Allows(plan,date,600,30));
    }
}
