import {
  HubConnection,
  HubConnectionBuilder,
  HubConnectionState,
  LogLevel,
} from "@microsoft/signalr";

export interface NotificationMessage {
  title: string;
  message: string;
  createdAtUtc: string;
}

const HUB_URL = "/hubs/notifications";
const CSRF_HEADER = "X-CSRF-Protection";

class NotificationService {
  private connection: HubConnection;

  constructor() {
    this.connection = new HubConnectionBuilder()
      .withUrl(HUB_URL, {
        withCredentials: true,
        headers: {
          [CSRF_HEADER]: "1",
        },
      })
      .withAutomaticReconnect()
      .configureLogging(LogLevel.Information)
      .build();
  }

  async start(): Promise<void> {
    if (
      this.connection.state === HubConnectionState.Connected ||
      this.connection.state === HubConnectionState.Connecting
    ) {
      return;
    }

    await this.connection.start();
    console.log("SignalR connected.");
  }

  async stop(): Promise<void> {
    if (
      this.connection.state !== HubConnectionState.Disconnected
    ) {
      await this.connection.stop();
      console.log("SignalR disconnected.");
    }
  }

  onNotification(
    callback: (notification: NotificationMessage) => void
  ): () => void {
    this.connection.on("ReceiveNotification", callback);

    return () => {
      this.connection.off("ReceiveNotification", callback);
    };
  }

  get state(): HubConnectionState {
    return this.connection.state;
  }
}

export const notificationService = new NotificationService();

