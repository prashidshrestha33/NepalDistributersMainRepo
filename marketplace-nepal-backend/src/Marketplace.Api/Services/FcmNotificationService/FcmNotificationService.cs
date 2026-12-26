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

        public async Task<string> SendTemplateNotificationAsync(
            string fcmToken,
            string templateKey,
            string defaultTitle,
            string defaultBody,
            Dictionary<string, string> placeholders,
            Dictionary<string, string>? data = null)
        {
            string title = defaultTitle;
            string body = defaultBody;

            try
            {
                var tpl = await _staticValueRepo.GetSingleAsync(new StaticValueFilter { key = templateKey });
                if (tpl != null)
                {
                    if (!string.IsNullOrWhiteSpace(tpl.StaticDesc)) title = tpl.StaticDesc;
                    if (!string.IsNullOrWhiteSpace(tpl.StaticData)) body = tpl.StaticData;
                }
            }
            catch { }

            if (placeholders != null)
            {
                foreach (var kv in placeholders)
                {
                    title = title.Replace(kv.Key, kv.Value ?? string.Empty);
                    body = body.Replace(kv.Key, kv.Value ?? string.Empty);
                }
            }

            return await SendToUserAsync(fcmToken, title, body, data);
        }

        public async Task<string> SendOrderNotificationAsync(
            string fcmToken,
            string orderId,
            string orderNumber)
        {
            var data = new Dictionary<string, string>
            {
                { "type", "order" },
                { "orderId", orderId },
                { "orderNumber", orderNumber },
                { "url", "/management/buyers-requests" }
            };

            return await SendTemplateNotificationAsync(
                fcmToken,
                "PushNewOrderTemplate",
                "New Order",
                $"Order #{orderNumber} has been placed for products in your category.",
                new Dictionary<string, string>
                {
                    { "#OrderNumber#", orderNumber },
                    { "#OrderId#", orderId }
                },
                data);
        }
    }

}
