using FirebaseAdmin.Messaging;
using Marketpalce.Repository.Repositories.StaticValueReop;
using Marketplace.Model.Models;

namespace Marketplace.Api.Services.FcmNotificationService
{
    public class FcmNotificationService : IFcmNotificationService
    {
        private readonly IStaticValueRepository _staticValueRepo;

        public FcmNotificationService(IStaticValueRepository staticValueRepo)
        {
            _staticValueRepo = staticValueRepo;
        }

        public async Task<string> SendToUserAsync(
            string fcmToken,
            string title,
            string body,
            Dictionary<string, string>? data = null)
        {
            var message = new Message()
            {
                Token = fcmToken,
                Notification = new Notification
                {
                    Title = title,
                    Body = body
                },
                Data = data ?? new Dictionary<string, string>()
            };

            return await FirebaseMessaging.DefaultInstance.SendAsync(message);
        }
        public async Task<string> SendNewMessageNotificationAsync(
            string fcmToken,
            string senderName,
            string messagePreview)
        {
            var data = new Dictionary<string, string>
        {
            { "type", "chat" },
            { "sender", senderName }
        };

            return await SendToUserAsync(
                fcmToken,
                $"New message from {senderName}",
                messagePreview,
                data
            );
        }

        public async Task<string> SendOrderNotificationAsync(
            string fcmToken,
            string orderId,
            string orderNumber)
        {
            string title = "New Order";
            string body = $"Order #{orderNumber} has been placed for products in your category.";

            try
            {
                var tpl = await _staticValueRepo.GetSingleAsync(new StaticValueFilter { key = "PushNewOrderTemplate" });
                if (tpl != null)
                {
                    if (!string.IsNullOrWhiteSpace(tpl.StaticDesc))
                        title = tpl.StaticDesc.Replace("#OrderNumber#", orderNumber).Replace("#OrderId#", orderId);
                    if (!string.IsNullOrWhiteSpace(tpl.StaticData))
                        body = tpl.StaticData.Replace("#OrderNumber#", orderNumber).Replace("#OrderId#", orderId);
                }
            }
            catch { }

            var data = new Dictionary<string, string>
            {
                { "type", "order" },
                { "orderId", orderId },
                { "orderNumber", orderNumber },
                { "url", "/management/buyers-requests" }
            };

            return await SendToUserAsync(
                fcmToken,
                title,
                body,
                data
            );
        }
    }

}
