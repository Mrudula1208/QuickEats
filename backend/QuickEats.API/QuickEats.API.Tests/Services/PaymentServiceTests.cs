using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Moq;
using QuickEats.API.DTos.Payment;
using QuickEats.API.Exceptions;
using QuickEats.API.Models;
using QuickEats.API.Repositories.Interfaces;
using QuickEats.API.Services;
using Xunit;

namespace QuickEats.API.Tests.Services
{
    public class PaymentServiceTests
    {
        private readonly Mock<IPaymentRepository> _paymentRepoMock;
        private readonly Mock<IOrderRepository> _orderRepoMock;
        private readonly PaymentService _paymentService;

        public PaymentServiceTests()
        {
            _paymentRepoMock = new Mock<IPaymentRepository>();
            _orderRepoMock = new Mock<IOrderRepository>();
            _paymentService = new PaymentService(_paymentRepoMock.Object, _orderRepoMock.Object);
        }

        private PaymentService CreatePaymentService(string environmentName, bool allowSimulatedSuccess)
        {
            var envMock = new Mock<IHostEnvironment>();
            envMock.SetupGet(e => e.EnvironmentName).Returns(environmentName);

            var config = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Payments:AllowSimulatedSuccess"] = allowSimulatedSuccess.ToString()
                })
                .Build();

            return new PaymentService(
                _paymentRepoMock.Object,
                _orderRepoMock.Object,
                envMock.Object,
                config);
        }

        [Fact]
        public async Task CreateAsync_WhenOrderCancelled_ThrowsBadRequestException()
        {
            _orderRepoMock.Setup(o => o.GetByIdAsync(10))
                .ReturnsAsync(new Order { Id = 10, Status = "Cancelled", TotalAmount = 250m });

            var ex = await Assert.ThrowsAsync<BadRequestException>(() =>
                _paymentService.CreateAsync(new CreatePaymentDto { OrderId = 10, PaymentMethod = "UPI" }));

            Assert.Contains("cancelled", ex.Message, StringComparison.OrdinalIgnoreCase);
            _paymentRepoMock.Verify(p => p.AddAsync(It.IsAny<Payment>()), Times.Never);
        }

        [Fact]
        public async Task CreateAsync_WhenDuplicateSuccessfulPaymentExists_ThrowsBadRequestException()
        {
            _orderRepoMock.Setup(o => o.GetByIdAsync(10))
                .ReturnsAsync(new Order { Id = 10, Status = "Pending", PaymentMethod = "UPI", TotalAmount = 250m });
            _paymentRepoMock.Setup(p => p.GetByOrderIdAsync(10))
                .ReturnsAsync(new Payment { Id = 1, OrderId = 10, PaymentStatus = "Success" });

            var ex = await Assert.ThrowsAsync<BadRequestException>(() =>
                _paymentService.CreateAsync(new CreatePaymentDto { OrderId = 10, PaymentMethod = "UPI" }));

            Assert.Contains("already exists", ex.Message, StringComparison.OrdinalIgnoreCase);
            _paymentRepoMock.Verify(p => p.AddAsync(It.IsAny<Payment>()), Times.Never);
        }

        [Fact]
        public async Task CreateAsync_WhenActivePendingPaymentExists_ThrowsBadRequestException()
        {
            _orderRepoMock.Setup(o => o.GetByIdAsync(10))
                .ReturnsAsync(new Order { Id = 10, Status = "Pending", PaymentMethod = "UPI", TotalAmount = 250m });
            _paymentRepoMock.Setup(p => p.GetByOrderIdAsync(10))
                .ReturnsAsync(new Payment { Id = 1, OrderId = 10, PaymentMethod = "Cash On Delivery", PaymentStatus = "Pending" });

            await Assert.ThrowsAsync<BadRequestException>(() =>
                _paymentService.CreateAsync(new CreatePaymentDto { OrderId = 10, PaymentMethod = "UPI" }));

            _paymentRepoMock.Verify(p => p.AddAsync(It.IsAny<Payment>()), Times.Never);
        }

        [Fact]
        public async Task CreateAsync_WhenPreviousPaymentFailed_AllowsRetryAndAddsNewPayment()
        {
            _orderRepoMock.Setup(o => o.GetByIdAsync(10))
                .ReturnsAsync(new Order { Id = 10, Status = "Pending", PaymentMethod = "UPI", TotalAmount = 365m });
            _paymentRepoMock.Setup(p => p.GetByOrderIdAsync(10))
                .ReturnsAsync(new Payment { Id = 1, OrderId = 10, PaymentStatus = "Failed" });

            var result = await _paymentService.CreateAsync(new CreatePaymentDto { OrderId = 10, PaymentMethod = "UPI" });

            Assert.Equal("Pending", result.PaymentStatus);
            _paymentRepoMock.Verify(p => p.AddAsync(It.Is<Payment>(pay =>
                pay.OrderId == 10 &&
                pay.Amount == 365m &&
                pay.PaymentMethod == "UPI" &&
                pay.PaymentStatus == "Pending"
            )), Times.Once);
            _paymentRepoMock.Verify(p => p.SaveChangesAsync(), Times.Once);
        }

        [Fact]
        public async Task SettlePendingCodPaymentAsync_WhenPendingCod_SetsSuccessAndSaves()
        {
            var payment = new Payment
            {
                Id = 5,
                OrderId = 10,
                PaymentMethod = "Cash On Delivery",
                PaymentStatus = "Pending"
            };
            _paymentRepoMock.Setup(p => p.GetByOrderIdAsync(10)).ReturnsAsync(payment);

            await _paymentService.SettlePendingCodPaymentAsync(10);

            Assert.Equal("Success", payment.PaymentStatus);
            _paymentRepoMock.Verify(p => p.Update(payment), Times.Once);
            _paymentRepoMock.Verify(p => p.SaveChangesAsync(), Times.Once);
        }

        [Theory]
        [InlineData("UPI", "Success")]
        [InlineData("UPI", "Pending")]
        [InlineData("Cash On Delivery", "Failed")]
        [InlineData("Cash On Delivery", "Success")]
        public async Task SettlePendingCodPaymentAsync_WhenNonCodOrNonPending_DoesNotUpdatePayment(string method, string status)
        {
            var payment = new Payment
            {
                Id = 6,
                OrderId = 10,
                PaymentMethod = method,
                PaymentStatus = status
            };
            _paymentRepoMock.Setup(p => p.GetByOrderIdAsync(10)).ReturnsAsync(payment);

            await _paymentService.SettlePendingCodPaymentAsync(10);

            Assert.Equal(status, payment.PaymentStatus);
            _paymentRepoMock.Verify(p => p.Update(It.IsAny<Payment>()), Times.Never);
            _paymentRepoMock.Verify(p => p.SaveChangesAsync(), Times.Never);
        }

        [Fact]
        public async Task CreateAsync_WhenCashOnDelivery_CreatesPendingPaymentWithOrderAmount()
        {
            _orderRepoMock.Setup(o => o.GetByIdAsync(10))
                .ReturnsAsync(new Order { Id = 10, Status = "Pending", TotalAmount = 365m });
            _paymentRepoMock.Setup(p => p.GetByOrderIdAsync(10))
                .ReturnsAsync((Payment?)null);

            await _paymentService.CreateAsync(new CreatePaymentDto { OrderId = 10, PaymentMethod = "Cash On Delivery" });

            _paymentRepoMock.Verify(p => p.AddAsync(It.Is<Payment>(pay =>
                pay.OrderId == 10 &&
                pay.Amount == 365m &&
                pay.PaymentMethod == "Cash On Delivery" &&
                pay.PaymentStatus == "Pending"
            )), Times.Once);
            _paymentRepoMock.Verify(p => p.SaveChangesAsync(), Times.Once);
        }

        [Fact]
        public async Task SettlePendingCodPaymentAsync_WithSaveChangesFalse_StagesUpdateWithoutCallingSaveChanges()
        {
            var payment = new Payment
            {
                Id = 7,
                OrderId = 15,
                PaymentMethod = "Cash On Delivery",
                PaymentStatus = "Pending"
            };
            _paymentRepoMock.Setup(p => p.GetByOrderIdAsync(15)).ReturnsAsync(payment);

            await _paymentService.SettlePendingCodPaymentAsync(15, saveChanges: false);

            Assert.Equal("Success", payment.PaymentStatus);
            _paymentRepoMock.Verify(p => p.Update(payment), Times.Once);
            _paymentRepoMock.Verify(p => p.SaveChangesAsync(), Times.Never);
        }

        // Verifies in-process SemaphoreSlim serialization across concurrent callers;
        // database-level uniqueness ([PaymentStatus] <> 'Failed') is tested in SqliteRepositoryAndConstraintTests.
        [Fact]
        public async Task CreateAsync_TwoConcurrentRequestsForSameOrder_AllowsOnlyOneSuccess()
        {
            Payment? storedPayment = null;

            _orderRepoMock.Setup(o => o.GetByIdAsync(77)).Returns(async () =>
            {
                await Task.Delay(25);
                return new Order { Id = 77, Status = "Pending", PaymentMethod = "UPI", TotalAmount = 400m };
            });

            _paymentRepoMock.Setup(p => p.GetByOrderIdAsync(77)).ReturnsAsync(() => storedPayment);
            _paymentRepoMock.Setup(p => p.AddAsync(It.IsAny<Payment>()))
                .Callback<Payment>(pay => storedPayment = pay)
                .Returns(Task.CompletedTask);

            var t1 = _paymentService.CreateAsync(new CreatePaymentDto { OrderId = 77, PaymentMethod = "UPI" });
            var t2 = _paymentService.CreateAsync(new CreatePaymentDto { OrderId = 77, PaymentMethod = "UPI" });

            var outcomes = new List<Exception?>();
            foreach (var t in new[] { t1, t2 })
            {
                try
                {
                    await t;
                    outcomes.Add(null);
                }
                catch (Exception ex)
                {
                    outcomes.Add(ex);
                }
            }

            Assert.Single(outcomes, ex => ex == null);
            var rejection = Assert.Single(outcomes, ex => ex != null);
            Assert.IsType<BadRequestException>(rejection);
            _paymentRepoMock.Verify(p => p.AddAsync(It.IsAny<Payment>()), Times.Once);
        }

        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("Bitcoin")]
        [InlineData("NetBanking")]
        public async Task CreateAsync_WhenInvalidPaymentMethod_ThrowsBadRequestException(string invalidMethod)
        {
            await Assert.ThrowsAsync<BadRequestException>(() =>
                _paymentService.CreateAsync(new CreatePaymentDto { OrderId = 10, PaymentMethod = invalidMethod }));

            _paymentRepoMock.Verify(p => p.AddAsync(It.IsAny<Payment>()), Times.Never);
        }

        [Theory]
        [InlineData("upi", "UPI")]
        [InlineData("card", "Card")]
        public async Task CreateAsync_InProduction_NeverMarksNonCodPaymentAsSuccessEvenWhenFlagEnabled(
            string inputMethod,
            string expectedCanonicalMethod)
        {
            var prodService = CreatePaymentService(Environments.Production, allowSimulatedSuccess: true);
            _orderRepoMock.Setup(o => o.GetByIdAsync(12))
                .ReturnsAsync(new Order { Id = 12, Status = "Pending", PaymentMethod = expectedCanonicalMethod, TotalAmount = 500m });
            _paymentRepoMock.Setup(p => p.GetByOrderIdAsync(12)).ReturnsAsync((Payment?)null);

            var result = await prodService.CreateAsync(new CreatePaymentDto
            {
                OrderId = 12,
                PaymentMethod = inputMethod
            });

            Assert.Equal(expectedCanonicalMethod, result.PaymentMethod);
            Assert.Equal("Pending", result.PaymentStatus);
        }

        [Fact]
        public async Task CreateAsync_InDevelopmentWithSimulatedFlag_AllowsOnlinePaymentSuccess()
        {
            var devService = CreatePaymentService(Environments.Development, allowSimulatedSuccess: true);
            _orderRepoMock.Setup(o => o.GetByIdAsync(13))
                .ReturnsAsync(new Order { Id = 13, Status = "Pending", PaymentMethod = "UPI", TotalAmount = 220m });
            _paymentRepoMock.Setup(p => p.GetByOrderIdAsync(13)).ReturnsAsync((Payment?)null);

            var result = await devService.CreateAsync(new CreatePaymentDto
            {
                OrderId = 13,
                PaymentMethod = "UPI"
            });

            Assert.Equal("Success", result.PaymentStatus);
        }

        [Theory]
        [InlineData("")]
        [InlineData("Completed")]
        [InlineData("Authorized")]
        public async Task UpdateStatusAsync_WhenInvalidStatus_ThrowsBadRequestException(string invalidStatus)
        {
            await Assert.ThrowsAsync<BadRequestException>(() =>
                _paymentService.UpdateStatusAsync(5, new UpdatePaymentStatusDto { PaymentStatus = invalidStatus }));

            _paymentRepoMock.Verify(p => p.SaveChangesAsync(), Times.Never);
        }

        [Theory]
        [InlineData("Success", "Pending")]
        [InlineData("Success", "Failed")]
        [InlineData("Success", "Refunded")]
        [InlineData("Failed", "Success")]
        [InlineData("Failed", "Refunded")]
        [InlineData("Failed", "Refund Pending")]
        [InlineData("Pending", "Refunded")]
        [InlineData("Pending", "Refund Pending")]
        [InlineData("Refunded", "Success")]
        [InlineData("Refunded", "Refund Pending")]
        [InlineData("Refund Pending", "Pending")]
        [InlineData("Refund Pending", "Success")]
        [InlineData("Refund Pending", "Failed")]
        [InlineData("Pending", "Pending")]
        public async Task UpdateStatusAsync_WhenIllegalTransition_ThrowsBadRequestException(string current, string target)
        {
            _paymentRepoMock.Setup(p => p.GetByIdAsync(9))
                .ReturnsAsync(new Payment { Id = 9, OrderId = 20, PaymentStatus = current });

            await Assert.ThrowsAsync<BadRequestException>(() =>
                _paymentService.UpdateStatusAsync(9, new UpdatePaymentStatusDto { PaymentStatus = target }));

            _paymentRepoMock.Verify(p => p.SaveChangesAsync(), Times.Never);
        }

        [Theory]
        [InlineData("Pending", "Success")]
        [InlineData("Pending", "Failed")]
        [InlineData("Success", "Refund Pending")]
        [InlineData("Refund Pending", "Refunded")]
        public async Task UpdateStatusAsync_WhenValidTransition_UpdatesStatusAndSaves(string current, string target)
        {
            var payment = new Payment { Id = 9, OrderId = 20, PaymentMethod = "UPI", PaymentStatus = current };
            _paymentRepoMock.Setup(p => p.GetByIdAsync(9)).ReturnsAsync(payment);
            _orderRepoMock.Setup(o => o.GetByIdAsync(20))
                .ReturnsAsync(new Order { Id = 20, Status = "Cancelled", PaymentMethod = "UPI" });

            await _paymentService.UpdateStatusAsync(9, new UpdatePaymentStatusDto { PaymentStatus = target });

            Assert.Equal(target, payment.PaymentStatus);
            _paymentRepoMock.Verify(p => p.Update(payment), Times.Once);
            _paymentRepoMock.Verify(p => p.SaveChangesAsync(), Times.Once);
        }

        [Fact]
        public async Task CreateAsync_WhenPaymentMethodDiffersFromOrder_ThrowsBadRequestException()
        {
            _orderRepoMock.Setup(o => o.GetByIdAsync(31))
                .ReturnsAsync(new Order { Id = 31, Status = "Pending", PaymentMethod = "Cash On Delivery", TotalAmount = 300m });

            var ex = await Assert.ThrowsAsync<BadRequestException>(() =>
                _paymentService.CreateAsync(new CreatePaymentDto { OrderId = 31, PaymentMethod = "UPI" }));

            Assert.Contains("does not match order", ex.Message, StringComparison.OrdinalIgnoreCase);
            _paymentRepoMock.Verify(p => p.AddAsync(It.IsAny<Payment>()), Times.Never);
        }

        [Fact]
        public async Task SettlePendingCodPaymentAsync_WhenOrderCancelled_DoesNotSettlePayment()
        {
            _orderRepoMock.Setup(o => o.GetByIdAsync(44))
                .ReturnsAsync(new Order { Id = 44, Status = "Cancelled", PaymentMethod = "Cash On Delivery" });
            var payment = new Payment { Id = 8, OrderId = 44, PaymentMethod = "Cash On Delivery", PaymentStatus = "Pending" };
            _paymentRepoMock.Setup(p => p.GetByOrderIdAsync(44)).ReturnsAsync(payment);

            await _paymentService.SettlePendingCodPaymentAsync(44, saveChanges: false);

            Assert.Equal("Pending", payment.PaymentStatus);
            _paymentRepoMock.Verify(p => p.Update(It.IsAny<Payment>()), Times.Never);
        }

        [Fact]
        public async Task HandleOrderCancellationAsync_VoidsPendingAndMarksOnlineSuccessAsRefundPending()
        {
            var pendingPayment = new Payment { Id = 1, OrderId = 50, PaymentMethod = "Cash On Delivery", PaymentStatus = "Pending" };
            _paymentRepoMock.Setup(p => p.GetByOrderIdAsync(50)).ReturnsAsync(pendingPayment);

            await _paymentService.HandleOrderCancellationAsync(50);
            Assert.Equal("Failed", pendingPayment.PaymentStatus);

            var paidOnline = new Payment { Id = 2, OrderId = 51, PaymentMethod = "UPI", PaymentStatus = "Success" };
            _paymentRepoMock.Setup(p => p.GetByOrderIdAsync(51)).ReturnsAsync(paidOnline);

            await _paymentService.HandleOrderCancellationAsync(51);
            Assert.Equal("Refund Pending", paidOnline.PaymentStatus);
        }

        [Fact]
        public async Task UpdateStatusAsync_CodToSuccessBeforeDelivered_ThrowsBadRequestException()
        {
            var payment = new Payment { Id = 10, OrderId = 60, PaymentMethod = "Cash On Delivery", PaymentStatus = "Pending" };
            _paymentRepoMock.Setup(p => p.GetByIdAsync(10)).ReturnsAsync(payment);
            _orderRepoMock.Setup(o => o.GetByIdAsync(60))
                .ReturnsAsync(new Order { Id = 60, Status = "Out for Delivery", PaymentMethod = "Cash On Delivery" });

            await Assert.ThrowsAsync<BadRequestException>(() =>
                _paymentService.UpdateStatusAsync(10, new UpdatePaymentStatusDto { PaymentStatus = "Success" }));
        }

        [Theory]
        [InlineData("Success", "Refund Pending")]
        [InlineData("Refund Pending", "Refunded")]
        public async Task UpdateStatusAsync_ToRefundedWhenOrderNotCancelled_ThrowsBadRequestException(string currentStatus, string targetStatus)
        {
            var payment = new Payment { Id = 11, OrderId = 61, PaymentMethod = "UPI", PaymentStatus = currentStatus };
            _paymentRepoMock.Setup(p => p.GetByIdAsync(11)).ReturnsAsync(payment);
            _orderRepoMock.Setup(o => o.GetByIdAsync(61))
                .ReturnsAsync(new Order { Id = 61, Status = "Confirmed", PaymentMethod = "UPI" });

            await Assert.ThrowsAsync<BadRequestException>(() =>
                _paymentService.UpdateStatusAsync(11, new UpdatePaymentStatusDto { PaymentStatus = targetStatus }));

            _paymentRepoMock.Verify(p => p.SaveChangesAsync(), Times.Never);
        }

        [Fact]
        public async Task UpdateStatusAsync_DirectSuccessToRefunded_EvenWhenOrderCancelled_ThrowsBadRequestExceptionAndDoesNotSave()
        {
            var payment = new Payment { Id = 12, OrderId = 62, PaymentMethod = "UPI", PaymentStatus = "Success" };
            _paymentRepoMock.Setup(p => p.GetByIdAsync(12)).ReturnsAsync(payment);
            _orderRepoMock.Setup(o => o.GetByIdAsync(62))
                .ReturnsAsync(new Order { Id = 62, Status = "Cancelled", PaymentMethod = "UPI" });

            var ex = await Assert.ThrowsAsync<BadRequestException>(() =>
                _paymentService.UpdateStatusAsync(12, new UpdatePaymentStatusDto { PaymentStatus = "Refunded" }));

            Assert.Contains("Invalid payment status transition", ex.Message);
            Assert.Equal("Success", payment.PaymentStatus);
            _paymentRepoMock.Verify(p => p.Update(It.IsAny<Payment>()), Times.Never);
            _paymentRepoMock.Verify(p => p.SaveChangesAsync(), Times.Never);
        }

        [Fact]
        public async Task UpdateStatusAsync_NonCodRefundSequence_SuccessToRefundPendingToRefunded_SucceedsForCancelledOrder()
        {
            var payment = new Payment { Id = 13, OrderId = 63, PaymentMethod = "Card", PaymentStatus = "Success" };
            _paymentRepoMock.Setup(p => p.GetByIdAsync(13)).ReturnsAsync(payment);
            _orderRepoMock.Setup(o => o.GetByIdAsync(63))
                .ReturnsAsync(new Order { Id = 63, Status = "Cancelled", PaymentMethod = "Card" });

            await _paymentService.UpdateStatusAsync(13, new UpdatePaymentStatusDto { PaymentStatus = "Refund Pending" });
            Assert.Equal("Refund Pending", payment.PaymentStatus);

            await _paymentService.UpdateStatusAsync(13, new UpdatePaymentStatusDto { PaymentStatus = "Refunded" });
            Assert.Equal("Refunded", payment.PaymentStatus);
            _paymentRepoMock.Verify(p => p.SaveChangesAsync(), Times.Exactly(2));
        }

        [Fact]
        public async Task UpdateStatusAsync_CodPaymentCannotEnterOnlineRefundStates_ThrowsBadRequestException()
        {
            var codPayment = new Payment { Id = 14, OrderId = 64, PaymentMethod = "Cash On Delivery", PaymentStatus = "Success" };
            _paymentRepoMock.Setup(p => p.GetByIdAsync(14)).ReturnsAsync(codPayment);
            _orderRepoMock.Setup(o => o.GetByIdAsync(64))
                .ReturnsAsync(new Order { Id = 64, Status = "Cancelled", PaymentMethod = "Cash On Delivery" });

            var ex = await Assert.ThrowsAsync<BadRequestException>(() =>
                _paymentService.UpdateStatusAsync(14, new UpdatePaymentStatusDto { PaymentStatus = "Refund Pending" }));

            Assert.Contains("Cash On Delivery", ex.Message);
            _paymentRepoMock.Verify(p => p.SaveChangesAsync(), Times.Never);
        }

        [Fact]
        public async Task DeleteAsync_WhenMissingThrowsNotFound_AndWhenPresentDeletesAndSaves()
        {
            _paymentRepoMock.Setup(p => p.GetByIdAsync(404)).ReturnsAsync((Payment?)null);
            await Assert.ThrowsAsync<NotFoundException>(() => _paymentService.DeleteAsync(404));

            var payment = new Payment { Id = 15, OrderId = 65, PaymentStatus = "Failed" };
            _paymentRepoMock.Setup(p => p.GetByIdAsync(15)).ReturnsAsync(payment);

            await _paymentService.DeleteAsync(15);

            _paymentRepoMock.Verify(p => p.Delete(payment), Times.Once);
            _paymentRepoMock.Verify(p => p.SaveChangesAsync(), Times.Once);
        }
    }
}
