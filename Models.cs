using System;

namespace HttpMonitorApp
{
    // Модель для лога запроса
    public class RequestLog
    {
        public DateTime Time { get; set; }
        public string Method { get; set; } = string.Empty;
        public string Url { get; set; } = string.Empty;
        public int Status { get; set; }
        public long Duration { get; set; }
        public string Body { get; set; } = string.Empty;
    }

    // Модель для сохраненного сообщения (из POST запроса)
    public class SavedMessage
    {
        public string Id { get; set; } = string.Empty;
        public DateTime ReceivedTime { get; set; }
        public string Content { get; set; } = string.Empty;
    }

    // Модель для графика нагрузки
    public class LoadMetric
    {
        public string TimeLabel { get; set; } = string.Empty;
        public int Count { get; set; }
        // Высота бара в процентах (0-100) для привязки в XAML
        public double BarHeightPercent { get; set; }
    }
}