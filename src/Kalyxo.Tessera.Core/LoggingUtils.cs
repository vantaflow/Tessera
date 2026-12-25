using System.Diagnostics;
using System.Text.Json;

namespace Kalyxo.Tessera.Core.Utilities
{
    /// <summary>
    /// Writes timestamped (UTC) log lines to the console. Context objects are appended as JSON; no level
    /// filtering or masking of sensitive data is applied.
    /// </summary>
    public static class LoggingUtils
    {
        private static readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            WriteIndented = false
        };

        /// <summary>
        /// Writes an INFO line.
        /// </summary>
        /// <param name="message">Text of the entry.</param>
        /// <param name="context">Optional object appended as JSON, or as its ToString result if serialization fails.</param>
        public static void LogInformation(string message, object? context = null)
        {
            var logMessage = FormatMessage(message, context);
            Console.WriteLine($"[INFO] {DateTime.UtcNow:yyyy-MM-dd HH:mm:ss} - {logMessage}");
        }

        /// <summary>
        /// Writes a WARN line.
        /// </summary>
        /// <param name="message">Text of the entry.</param>
        /// <param name="context">Optional object appended as JSON, or as its ToString result if serialization fails.</param>
        public static void LogWarning(string message, object? context = null)
        {
            var logMessage = FormatMessage(message, context);
            Console.WriteLine($"[WARN] {DateTime.UtcNow:yyyy-MM-dd HH:mm:ss} - {logMessage}");
        }

        /// <summary>
        /// Writes an ERROR line. Of the exception, only the message is written, without stack trace or inner
        /// exception.
        /// </summary>
        /// <param name="message">Text of the entry.</param>
        /// <param name="exception">Optional exception.</param>
        /// <param name="context">Optional object appended as JSON, or as its ToString result if serialization fails.</param>
        public static void LogError(string message, Exception? exception = null, object? context = null)
        {
            var logMessage = FormatMessage(message, context);
            if (exception != null)
            {
                Console.WriteLine($"[ERROR] {DateTime.UtcNow:yyyy-MM-dd HH:mm:ss} - {logMessage} - Exception: {exception.Message}");
            }
            else
            {
                Console.WriteLine($"[ERROR] {DateTime.UtcNow:yyyy-MM-dd HH:mm:ss} - {logMessage}");
            }
        }

        /// <summary>
        /// Writes a DEBUG line; it is always written, whatever the build configuration.
        /// </summary>
        /// <param name="message">Text of the entry.</param>
        /// <param name="context">Optional object appended as JSON, or as its ToString result if serialization fails.</param>
        public static void LogDebug(string message, object? context = null)
        {
            var logMessage = FormatMessage(message, context);
            Console.WriteLine($"[DEBUG] {DateTime.UtcNow:yyyy-MM-dd HH:mm:ss} - {logMessage}");
        }

        /// <summary>
        /// Writes an INFO line describing a transaction event.
        /// </summary>
        /// <param name="transactionId">Transaction identifier.</param>
        /// <param name="eventType">Event name.</param>
        /// <param name="details">Optional data, written as given.</param>
        public static void LogTransactionEvent(string transactionId, string eventType, object? details = null)
        {
            LogInformation($"Transaction {eventType}", new { TransactionId = transactionId, EventType = eventType, Details = details });
        }

        /// <summary>
        /// Writes an INFO line for an API call, whatever its status code. Request and response objects are written
        /// unmasked.
        /// </summary>
        /// <param name="endpoint">Endpoint called.</param>
        /// <param name="method">HTTP method.</param>
        /// <param name="statusCode">HTTP status code.</param>
        /// <param name="duration">Duration of the call, in the unit chosen by the caller.</param>
        /// <param name="request">Optional request data.</param>
        /// <param name="response">Optional response data.</param>
        public static void LogApiCall(string endpoint, string method, int statusCode, long duration, object? request = null, object? response = null)
        {
            LogInformation($"API call completed", new 
            { 
                Endpoint = endpoint, 
                Method = method, 
                StatusCode = statusCode, 
                Duration = duration,
                Request = request,
                Response = response
            });
        }

        /// <summary>
        /// Writes a WARN line describing a security event.
        /// </summary>
        /// <param name="eventType">Event name.</param>
        /// <param name="userId">Optional user identifier.</param>
        /// <param name="ipAddress">Optional IP address.</param>
        /// <param name="details">Optional data, written as given.</param>
        public static void LogSecurityEvent(string eventType, string? userId = null, string? ipAddress = null, object? details = null)
        {
            LogWarning($"Security event: {eventType}", new 
            { 
                EventType = eventType, 
                UserId = userId, 
                IpAddress = ipAddress, 
                Details = details,
                Timestamp = DateTime.UtcNow
            });
        }

        /// <summary>
        /// Writes an INFO line describing a business event.
        /// </summary>
        /// <param name="eventType">Event name.</param>
        /// <param name="category">Optional category.</param>
        /// <param name="details">Optional data, written as given.</param>
        public static void LogBusinessEvent(string eventType, string? category = null, object? details = null)
        {
            LogInformation($"Business event: {eventType}", new 
            { 
                EventType = eventType, 
                Category = category, 
                Details = details,
                Timestamp = DateTime.UtcNow
            });
        }

        /// <summary>
        /// Writes an INFO line for a successful data access, or an ERROR line for a failed one.
        /// </summary>
        /// <param name="operation">Operation name.</param>
        /// <param name="entity">Entity accessed.</param>
        /// <param name="duration">Duration in milliseconds.</param>
        /// <param name="success">Whether the operation succeeded.</param>
        /// <param name="parameters">Optional parameters, written unmasked.</param>
        public static void LogDataAccess(string operation, string entity, long duration, bool success, object? parameters = null)
        {
            var message = $"Data access {operation} on {entity} {(success ? "completed" : "failed")} in {duration}ms";
            
            if (success)
            {
                LogInformation(message, new { Operation = operation, Entity = entity, Duration = duration, Parameters = parameters });
            }
            else
            {
                LogError(message, null, new { Operation = operation, Entity = entity, Duration = duration, Parameters = parameters });
            }
        }

        /// <summary>
        /// Writes an INFO line for a successful cache operation, or a WARN line for a failed one. The key is written
        /// as is.
        /// </summary>
        /// <param name="operation">Operation name.</param>
        /// <param name="key">Cache key.</param>
        /// <param name="success">Whether the operation succeeded.</param>
        /// <param name="durationMs">Optional duration in milliseconds.</param>
        public static void LogCacheOperation(string operation, string key, bool success, long? durationMs = null)
        {
            var message = $"Cache {operation} for key '{key}' {(success ? "completed" : "failed")}";
            
            if (success)
            {
                LogInformation(message, new { Operation = operation, Key = key, DurationMs = durationMs });
            }
            else
            {
                LogWarning(message, new { Operation = operation, Key = key, DurationMs = durationMs });
            }
        }

        private static string FormatMessage(string message, object? context)
        {
            if (context == null)
                return message;

            try
            {
                var contextJson = JsonSerializer.Serialize(context, JsonOptions);
                return $"{message} | Context: {contextJson}";
            }
            catch
            {
                return $"{message} | Context: {context}";
            }
        }

        /// <summary>
        /// Times an operation: logs a line when created and another, with the elapsed milliseconds, when disposed.
        /// </summary>
        public class PerformanceLogger : IDisposable
        {
            private readonly string _operationName;
            private readonly Stopwatch _stopwatch;

            /// <summary>
            /// Starts the timer and logs the start of the operation.
            /// </summary>
            /// <param name="operationName">Name written in the log lines.</param>
            public PerformanceLogger(string operationName)
            {
                _operationName = operationName;
                _stopwatch = Stopwatch.StartNew();
                LogInformation($"Starting operation: {_operationName}");
            }

            /// <summary>
            /// Stops the timer and logs the operation as completed, even if <see cref="LogFailure"/> was called before.
            /// </summary>
            public void Dispose()
            {
                _stopwatch.Stop();
                LogInformation($"Completed operation: {_operationName} in {_stopwatch.ElapsedMilliseconds}ms");
            }

            /// <summary>
            /// Stops the timer and logs the operation as failed, with the exception message.
            /// </summary>
            public void LogFailure(Exception exception)
            {
                _stopwatch.Stop();
                LogError($"Operation {_operationName} failed after {_stopwatch.ElapsedMilliseconds}ms", exception);
            }
        }
    }
}
