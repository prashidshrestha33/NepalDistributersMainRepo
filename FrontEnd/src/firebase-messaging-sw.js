importScripts('https://www.gstatic.com/firebasejs/10.7.1/firebase-app-compat.js');
importScripts('https://www.gstatic.com/firebasejs/10.7.1/firebase-messaging-compat.js');

const firebaseConfig = {
  apiKey: "AIzaSyCRJKZyJioysAUkE_vdT9pwMTpoDyL8454",
  authDomain: "nepaldesc.firebaseapp.com",
  projectId: "nepaldesc",
  storageBucket: "nepaldesc.firebasestorage.app",
  messagingSenderId: "645452779517",
  appId: "1:645452779517:web:992c60059f644eb84c5394",
  measurementId: "G-93K9BCR347"
};

firebase.initializeApp(firebaseConfig);
const messaging = firebase.messaging();

messaging.onBackgroundMessage(function (payload) {

  const title = payload.notification?.title || "New Notification";

  const options = {
    body: payload.notification?.body || "",
    data: {
      url: payload.data?.url || '/'
    },
    requireInteraction: true   // keeps popup visible until click
  };

  self.registration.showNotification(title, options);
});

self.addEventListener('notificationclick', (event) => {
  event.notification.close();
  
  const urlToOpen = event.notification.data?.url || '/';

  event.waitUntil(
    clients.matchAll({ type: 'window', includeUncontrolled: true })
      .then((clientList) => {
        for (let client of clientList) {
          if (client.url === urlToOpen && 'focus' in client) return client.focus();
        }
        if (clients.openWindow) return clients.openWindow(urlToOpen);
      })
  );
});
