using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using NuciLog.Core;
using NuciWeb.HTTP;

namespace NuciAPI.Middleware.Logging
{
    internal sealed class RequestLoggingMiddleware(
        RequestDelegate next,
        ILogger logger) : NuciApiMiddleware(next)
    {
        public override async Task InvokeAsync(HttpContext context)
        {
            Stopwatch stopwatch = Stopwatch.StartNew();

            string ipAddress = GetClientIpAddress(context);

            IEnumerable<LogInfo> logInfos =
            [
                new LogInfo(MyLogInfoKey.Method, context.Request.Method),
                new LogInfo(MyLogInfoKey.Path, context.Request.Path),
                new LogInfo(MyLogInfoKey.QueryString, context.Request.QueryString.ToString()),
                new LogInfo(MyLogInfoKey.IpAddress, ipAddress),
                new LogInfo(MyLogInfoKey.Hostname, NetworkUtils.GetHostnames(ipAddress)),
                new LogInfo(MyLogInfoKey.Host, context.Request.Host.Value),
                new LogInfo(MyLogInfoKey.Protocol, context.Request.Protocol),
                new LogInfo(MyLogInfoKey.ContentType, context.Request.ContentType),
                new LogInfo(MyLogInfoKey.ContentLength, context.Request.ContentLength),
                new LogInfo(MyLogInfoKey.Accept, TryGetHeaderValue(context.Request, "Accept")),
                new LogInfo(MyLogInfoKey.UserAgent, TryGetHeaderValue(context.Request, "User-Agent")),
                new LogInfo(MyLogInfoKey.ClientId, TryGetHeaderValue(context.Request, NuciApiHeaderNames.ClientId)),
                new LogInfo(MyLogInfoKey.RequestId, TryGetHeaderValue(context.Request, NuciApiHeaderNames.RequestId)),
                new LogInfo(MyLogInfoKey.Timestamp, TryGetHeaderValue(context.Request, NuciApiHeaderNames.Timestamp)),
                new LogInfo(MyLogInfoKey.HmacToken, TryGetHeaderValue(context.Request, NuciApiHeaderNames.HmacToken))
            ];

            logger.Info(
                MyOperation.HttpRequest,
                OperationStatus.Started,
                logInfos);

            try
            {
                await Next(context);
            }
            catch (Exception ex)
            {
                logger.Error(
                    MyOperation.HttpRequest,
                    OperationStatus.Failure,
                    ex,
                    logInfos);

                throw;
            }

            int statusCode = context.Response.StatusCode;
            stopwatch.Stop();

            logInfos = logInfos
                .Append(new LogInfo(MyLogInfoKey.StatusCode, statusCode))
                .Append(new LogInfo(MyLogInfoKey.ElapsedMilliseconds, stopwatch.ElapsedMilliseconds));

            if (statusCode >= 200 && statusCode < 300)
            {
                logger.Info(
                    MyOperation.HttpRequest,
                    OperationStatus.Success,
                    logInfos);
            }
            else
            {
                logger.Error(
                    MyOperation.HttpRequest,
                    OperationStatus.Failure,
                    logInfos);
            }
        }
    }
}