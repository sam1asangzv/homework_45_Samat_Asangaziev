using System.Net;
using System.Text;
using System.Text.Json;

namespace ConsoleApp5;

public class DumbHttpServer
{
    private const string EmployeesFileName = "employees.json";

    private string _siteDirectory = "";
    private HttpListener _listener = new();
    private int _port;

    public async Task RunAsync(string path, int port)
    {
        _siteDirectory = path;
        _port = port;

        _listener = new HttpListener();
        _listener.Prefixes.Add("http://localhost:" + _port + "/");
        _listener.Start();

        Console.WriteLine("Server is running");
        Console.WriteLine("site directory: " + _siteDirectory);
        Console.WriteLine("GET  http://localhost:" + _port + "/showEmployees.html?IdFrom=1&IdTo=4");
        Console.WriteLine("POST http://localhost:" + _port + "/showText.html");
        Console.WriteLine("POST http://localhost:" + _port + "/addEmployee.html");

        await ListenAsync();
    }

    private async Task ListenAsync()
    {
        try
        {
            while (true)
            {
                HttpListenerContext context = await _listener.GetContextAsync();
                Process(context);
            }
        }
        catch (Exception e)
        {
            Console.WriteLine(e);
            Stop();
        }
    }

    public void Process(HttpListenerContext context)
    {
        string path = context.Request.Url?.AbsolutePath ?? "/";
        Console.WriteLine(context.Request.HttpMethod + " " + context.Request.RawUrl);

        try
        {
            if (path.Equals("/showEmployees.html", StringComparison.OrdinalIgnoreCase))
            {
                if (context.Request.HttpMethod == "GET")
                {
                    ShowEmployees(context);
                }
                else
                {
                    SendHtml(context.Response, HttpStatusCode.MethodNotAllowed, "<h1>Use GET</h1>");
                }

                return;
            }

            if (path.Equals("/showText.html", StringComparison.OrdinalIgnoreCase))
            {
                if (context.Request.HttpMethod == "POST")
                {
                    ShowText(context);
                }
                else
                {
                    SendHtml(context.Response, HttpStatusCode.MethodNotAllowed, "<h1>Use POST</h1>");
                }

                return;
            }

            if (path.Equals("/addEmployee.html", StringComparison.OrdinalIgnoreCase))
            {
                if (context.Request.HttpMethod == "POST")
                {
                    AddEmployee(context);
                }
                else
                {
                    SendHtml(context.Response, HttpStatusCode.MethodNotAllowed, "<h1>Use POST</h1>");
                }

                return;
            }

            SendStaticFile(context, path);
        }
        catch (Exception e)
        {
            Console.WriteLine(e.Message);
            SendHtml(context.Response, HttpStatusCode.InternalServerError, "<h1>Internal Server Error</h1>");
        }
    }

    private void ShowEmployees(HttpListenerContext context)
    {
        List<Employee> employees = ReadEmployees()
            .OrderBy(employee => employee.Id)
            .ToList();

        int? idFrom = TryGetIntQueryValue(context.Request, "IdFrom");
        int? idTo = TryGetIntQueryValue(context.Request, "IdTo");

        if (idFrom.HasValue)
        {
            employees = employees
                .Where(employee => employee.Id >= idFrom.Value)
                .ToList();
        }

        if (idTo.HasValue)
        {
            employees = employees
                .Where(employee => employee.Id <= idTo.Value)
                .ToList();
        }

        StringBuilder rows = new();

        foreach (Employee employee in employees)
        {
            rows.AppendLine($"""
                             <tr>
                                 <td>{employee.Id}</td>
                                 <td>{WebUtility.HtmlEncode(employee.Name)}</td>
                                 <td>{employee.Age}</td>
                             </tr>
                             """);
        }

        string html = """
                      <!doctype html>
                      <html lang="en">
                      <head>
                          <meta charset="utf-8">
                          <title>Employees</title>
                          <style>
                              body {
                                  font-family: "Times New Roman", Times, serif;
                                  color: #000;
                                  background: #fff;
                              }

                              h1 {
                                  margin: 16px 0 12px;
                                  font-size: 32px;
                              }

                              table {
                                  border-collapse: collapse;
                                  width: 620px;
                              }

                              th,
                              td {
                                  padding: 2px 12px;
                                  text-align: left;
                              }

                              th {
                                  font-weight: 700;
                              }

                              td:first-child,
                              th:first-child {
                                  width: 56px;
                              }

                              td:nth-child(2),
                              th:nth-child(2) {
                                  width: 360px;
                              }
                          </style>
                      </head>
                      <body>
                          <h1>Employees</h1>
                          <table>
                              <thead>
                                  <tr>
                                      <th>ID</th>
                                      <th>Name</th>
                                      <th>Age</th>
                                  </tr>
                              </thead>
                              <tbody>
                      {{ROWS}}
                              </tbody>
                          </table>
                      </body>
                      </html>
                      """.Replace("{{ROWS}}", rows.ToString());

        SendHtml(context.Response, HttpStatusCode.OK, html);
    }

    private void ShowText(HttpListenerContext context)
    {
        TextRequest? request = ReadJsonBody<TextRequest>(context.Request);
        string text = request?.Text ?? "";

        string html = """
                      <!doctype html>
                      <html lang="en">
                      <head>
                          <meta charset="utf-8">
                          <title>Text</title>
                      </head>
                      <body>
                          <h1 style="font-family: Arial, sans-serif; font-size: 32px;">{{TEXT}}</h1>
                      </body>
                      </html>
                      """.Replace("{{TEXT}}", WebUtility.HtmlEncode(text));

        SendHtml(context.Response, HttpStatusCode.OK, html);
    }

    private void AddEmployee(HttpListenerContext context)
    {
        Employee? employee = ReadJsonBody<Employee>(context.Request);

        if (employee is null)
        {
            SendHtml(context.Response, HttpStatusCode.BadRequest, "<h1>Bad Request</h1>");
            return;
        }

        List<Employee> employees = ReadEmployees();
        employees.Add(employee);
        WriteEmployees(employees.OrderBy(item => item.Id).ToList());

        context.Response.StatusCode = (int)HttpStatusCode.Redirect;
        context.Response.RedirectLocation = "/showEmployees.html";
        context.Response.OutputStream.Close();
    }

    private T? ReadJsonBody<T>(HttpListenerRequest request)
    {
        using StreamReader reader = new(request.InputStream, request.ContentEncoding);
        string body = reader.ReadToEnd();

        return JsonSerializer.Deserialize<T>(
            body,
            new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            });
    }

    private List<Employee> ReadEmployees()
    {
        string json = File.ReadAllText(GetEmployeesFilePath());

        return JsonSerializer.Deserialize<List<Employee>>(
            json,
            new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            }) ?? [];
    }

    private void WriteEmployees(List<Employee> employees)
    {
        string json = JsonSerializer.Serialize(
            employees,
            new JsonSerializerOptions
            {
                WriteIndented = true
            });

        File.WriteAllText(GetEmployeesFilePath(), json);
    }

    private string GetEmployeesFilePath()
    {
        string siteFile = Path.Combine(_siteDirectory, EmployeesFileName);

        if (File.Exists(siteFile))
        {
            return siteFile;
        }

        string outputFile = Path.Combine(AppContext.BaseDirectory, "site", EmployeesFileName);

        if (File.Exists(outputFile))
        {
            return outputFile;
        }

        return Path.Combine(AppContext.BaseDirectory, EmployeesFileName);
    }

    private int? TryGetIntQueryValue(HttpListenerRequest request, string name)
    {
        string? value = request.QueryString[name];

        if (int.TryParse(value, out int result))
        {
            return result;
        }

        return null;
    }

    private void SendStaticFile(HttpListenerContext context, string path)
    {
        string filename = path.TrimStart('/');
        filename = Path.Combine(_siteDirectory, filename);

        if (!File.Exists(filename))
        {
            SendHtml(context.Response, HttpStatusCode.NotFound, "<h1>Not Found</h1>");
            return;
        }

        string content = File.ReadAllText(filename);
        context.Response.ContentType = GetContentType(filename);
        Send(context.Response, HttpStatusCode.OK, content);
    }

    private string GetContentType(string filename)
    {
        Dictionary<string, string> dictionary = new()
        {
            { ".css", "text/css" },
            { ".html", "text/html; charset=utf-8" },
            { ".ico", "image/x-icon" },
            { ".js", "application/x-javascript" },
            { ".json", "application/json" },
            { ".png", "image/png" }
        };

        string fileExtension = Path.GetExtension(filename);

        return dictionary.GetValueOrDefault(fileExtension, "text/plain; charset=utf-8");
    }

    private void SendHtml(HttpListenerResponse response, HttpStatusCode statusCode, string html)
    {
        response.ContentType = "text/html; charset=utf-8";
        Send(response, statusCode, html);
    }

    private void Send(HttpListenerResponse response, HttpStatusCode statusCode, string content)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(content);

        response.StatusCode = (int)statusCode;
        response.ContentLength64 = bytes.Length;
        response.OutputStream.Write(bytes, 0, bytes.Length);
        response.OutputStream.Flush();
        response.OutputStream.Close();
    }

    public void Stop()
    {
        _listener.Abort();
        _listener.Stop();
    }
}

public class Employee
{
    public int Id { get; set; }

    public string Name { get; set; } = "";

    public int Age { get; set; }
}

public class TextRequest
{
    public string Text { get; set; } = "";
}
