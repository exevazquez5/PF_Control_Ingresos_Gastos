using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using ExpensesTracker.api.Data;
using ExpensesTracker.api.Interfaces;
using ExpensesTracker.api.Models;
using Microsoft.Extensions.DependencyInjection;

namespace ExpensesTracker.api.Tests;

public class ServiceReimbursementTests(TestingApiFactory factory) : IClassFixture<TestingApiFactory>
{
    [Fact]
    public async Task UndatedReceiptSettlesTheShareAndStaysOutOfCashFlow()
    {
        using var client = factory.CreateClient();
        using var scope = factory.Services.CreateScope();
        var tokenService = scope.ServiceProvider.GetRequiredService<ITokenService>();
        var userId = TestingApiFactory.UserA;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            tokenService.GenerateToken(new User { Id = userId, Username = "usera", Role = "User" }));

        var date = new DateTime(2025, 12, 1);
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var service = new SharedService { UserId = userId, Name = "Luz", Provider = "Edenor", CategoryId = TestingApiFactory.CategoryGasto, DueDay = 1 };
        var bill = new SharedServiceBill
        {
            UserId = userId, Service = service, Period = date, PaidAt = date, DueDate = date,
            ServiceNameSnapshot = service.Name, ProviderSnapshot = service.Provider, GrossAmount = 100m
        };
        bill.Shares.Add(new SharedServiceBillShare { ParticipantNameSnapshot = "Norma", AgreedAmount = 25m });
        bill.Shares.Add(new SharedServiceBillShare { ParticipantNameSnapshot = "Chela", AgreedAmount = 25m });
        db.SharedServiceBills.Add(bill);
        await db.SaveChangesAsync();
        var route = $"/api/expense-workspace/bills/{bill.Id}/reimbursements";

        using var invalid = await client.PostAsJsonAsync(route, new { participantName = "Norma", amount = 25m });
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        using var contradictory = await client.PostAsJsonAsync(route,
            new { participantName = "Norma", amount = 25m, date, historicalUndated = true });
        Assert.Equal(HttpStatusCode.BadRequest, contradictory.StatusCode);

        var historical = new { participantName = "Norma", amount = 25m, historicalUndated = true };
        using var received = await client.PostAsJsonAsync(route, historical);
        received.EnsureSuccessStatusCode();
        using var duplicate = await client.PostAsJsonAsync(route, historical);
        Assert.Equal(HttpStatusCode.BadRequest, duplicate.StatusCode);
        using var dated = await client.PostAsJsonAsync(route, new { participantName = "Chela", amount = 25m, date });
        dated.EnsureSuccessStatusCode();

        var bills = await client.GetFromJsonAsync<JsonElement>("/api/expense-workspace/bills?year=2025");
        var payments = Assert.Single(bills.EnumerateArray()).GetProperty("reimbursements").EnumerateArray().ToArray();
        Assert.Equal(50m, payments.Sum(payment => payment.GetProperty("amount").GetDecimal()));
        var undated = Assert.Single(payments, payment => payment.GetProperty("participantName").GetString() == "Norma");
        Assert.Equal(JsonValueKind.Null, undated.GetProperty("date").ValueKind);

        foreach (var filter in new[] { "", "?year=2025&month=12" })
        {
            var movements = await client.GetFromJsonAsync<JsonElement>($"/api/expense-workspace/reimbursements{filter}");
            var movement = Assert.Single(movements.EnumerateArray());
            Assert.Equal("Chela", movement.GetProperty("participantName").GetString());
            Assert.Equal(25m, movement.GetProperty("amount").GetDecimal());
        }
    }
}
