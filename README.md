# README.md
```markdown
# Unity 账号登录系统
## 项目整体方案
Unity 客户端 + ASP.NET Core C# 后端 + MySQL 数据库。

## 一、基础技术说明
1. **数据库类型**
MySQL 8.0+，本地默认连接配置：地址127.0.0.1，端口3306，账号root，密码root，业务数据库`game_login_db`，数据表`userstable`存储用户账号密码。

2. **后端运行环境与框架**
运行环境：**.NET 8 SDK**
后端框架：**C# ASP.NET Core WebAPI**
创建后端项目使用命令 `dotnet new webapi`，项目标准结构包含`Program.cs`配置文件、`Controllers`接口控制器。

3. **客户端与服务端对接通信方式**
通信规范：**RESTful HTTP POST 接口**，数据传输格式为JSON。
- Unity客户端：仅使用引擎原生`UnityWebRequest`发送网络请求，未引入任何第三方网络插件；请求头指定`Content-Type:application/json`，拼接JSON字符串传递账号密码参数。
- 后端提供两个业务接口：
  - 注册接口：`http://localhost:8080/api/user/register`
  - 登录接口：`http://localhost:8080/api/user/login`
- 跨域支持：后端`Program.cs`中全局配置跨域策略`AllowAll`，放行所有客户端来源，解决Unity编辑器本地调试跨域报错问题。
- 完整数据流转链路：Unity登录UI界面 → HTTP POST网络请求 → .NET C#后端业务逻辑 → MySQL数据库读写。

## 二、数据库初始化步骤
1. 打开MySQL Workbench，使用`root/root`登录本地数据库；
2. 新建查询窗口，执行以下SQL语句初始化数据库与用户表：
```sql
-- 创建数据库
CREATE DATABASE game_login_db;
USE game_login_db;

-- 创建用户表（存放账号密码）
SELECT * FROM userstable;
CREATE TABLE userstable (
    userid INT AUTO_INCREMENT PRIMARY KEY,
    username VARCHAR(20) NOT NULL UNIQUE,
    password VARCHAR(20) NOT NULL
);
```
3. 执行无报错即初始化完成。

## 三、C# ASP.NET Core 后端部署与启动
### 1. 创建后端项目
1. 新建空文件夹`LoginBackEnd`，文件夹地址栏输入cmd打开命令行；
2. 依次执行创建项目、引入数据库驱动命令：
```bash
# 创建WebAPI后端项目
dotnet new webapi -n LoginApi
# 进入项目目录
cd LoginApi
# 引入MySQL连接驱动包
dotnet add package MySqlConnector
```

### 2. 后端核心代码修改
使用VS2022打开`LoginApi`项目，修改两处核心文件：
1. 替换`Program.cs`完整代码（包含跨域、服务端口配置）
```csharp
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();

// 允许Unity跨域访问
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAll", policy =>
    {
        policy.AllowAnyOrigin()
              .AllowAnyMethod()
              .AllowAnyHeader();
    });
});

var app = builder.Build();

app.UseCors("AllowAll");
app.UseRouting();
app.UseAuthorization();
app.MapControllers();

app.Run("http://localhost:8080");
```
2. 在Controllers文件夹新建`UserController.cs`登录注册接口控制器
```csharp
using Microsoft.AspNetCore.Mvc;
using MySqlConnector;

namespace LoginApi.Controllers;

[ApiController]
[Route("api/[controller]")]
public class UserController : ControllerBase
{
    // 数据库连接信息（和你安装 MySQL 的账号密码一致）
    private readonly string _connStr = "server=127.0.0.1;port=3306;database=game_login_db;user=root;password=root;";

    // 登录接口
    [HttpPost("login")]
    public async Task<IActionResult> Login([FromBody] UserDto dto)
    {
        await using var conn = new MySqlConnection(_connStr);
        await conn.OpenAsync();

        string sql = "SELECT * FROM userstable WHERE username=@name AND password=@pwd";
        await using var cmd = new MySqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("@name", dto.Username);
        cmd.Parameters.AddWithValue("@pwd", dto.Password);

        await using var reader = await cmd.ExecuteReaderAsync();
        if (await reader.ReadAsync())
        {
            return Ok(new { success = true, msg = "登录成功" });
        }
        return Ok(new { success = false, msg = "账号或密码错误" });
    }

    // 注册接口
    [HttpPost("register")]
    public async Task<IActionResult> Register([FromBody] UserDto dto)
    {
        dto.Username = dto.Username.Trim();
        dto.Password = dto.Password.Trim();
        Console.WriteLine($"收到注册，用户名：【{dto.Username}】");

        // 第一步：单独创建连接查询用户是否存在，用完立刻释放
        bool userExists;
        await using (var connCheck = new MySqlConnection(_connStr))
        {
            await connCheck.OpenAsync();
            string checkSql = "SELECT * FROM userstable WHERE username=@name";
            await using var checkCmd = new MySqlCommand(checkSql, connCheck);
            checkCmd.Parameters.AddWithValue("@name", dto.Username);
            await using var reader = await checkCmd.ExecuteReaderAsync();
            userExists = await reader.ReadAsync();
        } // 离开using，connCheck、reader、cmd全部自动销毁释放

        Console.WriteLine($"数据库查询结果：是否存在该用户 = {userExists}");
        if (userExists)
        {
            Console.WriteLine("判定用户已存在，返回提示");
            return Ok(new { success = false, msg = "用户名已存在" });
        }

        // 第二步：新建全新连接执行插入，不和查询共用连接
        await using (var connInsert = new MySqlConnection(_connStr))
        {
            await connInsert.OpenAsync();
            string insertSql = "INSERT INTO userstable(username,password) VALUES(@name,@pwd)";
            await using var insertCmd = new MySqlCommand(insertSql, connInsert);
            insertCmd.Parameters.AddWithValue("@name", dto.Username);
            insertCmd.Parameters.AddWithValue("@pwd", dto.Password);
            int rows = await insertCmd.ExecuteNonQueryAsync();
            Console.WriteLine($"插入成功，受影响行数：{rows}");
        }

        return Ok(new { success = true, msg = "注册成功" });
    }
}

// 接收客户端数据模型
public class UserDto
{
    public string Username { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
}```

### 3. 启动后端服务
在`LoginApi`目录cmd窗口执行启动命令：
```bash
dotnet run
```
控制台输出地址`http://localhost:8080`代表启动成功，**命令行窗口必须保持打开，关闭则后端停止运行**。

## 四、Unity客户端项目配置与运行
### 1. 创建Unity项目
1. Unity Hub使用2022.3.62f2版本，新建2D空项目；
2. 搭建登录UI层级：底层RawImage、用户名/密码InputField、提示Text、登录/注册Button，额外新建「引导页」场景；
3. File → Build Settings，将登录场景、引导页全部添加至构建场景列表。

### 2. Unity核心登录脚本`LoginManager.cs`
路径：Assets/LoginManager.cs，完整代码：
```csharp
using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Networking;
using System.Text;
using UnityEngine.SceneManagement;

public class LoginManager : MonoBehaviour
{
    public string targetSceneName = "引导页";

    // 输入框、提示文本拖入赋值
    public InputField usernameInput;
    public InputField passwordInput;
    public Text tipText;
    private readonly string LoginUrl = "http://localhost:8080/api/User";

    // 请求锁：标记是否正在发送注册请求
    private bool isRegistering = false;

    // 注册按钮绑定的点击事件
    public void OnRegisterBtnClick()
    {
        // 正在请求中，直接拦截重复点击
        if (isRegistering)
        {
            tipText.text = "注册处理中，请勿重复点击！";
            return;
        }

        // 去除账号首尾空格，避免隐形重复
        string userName = usernameInput.text.Trim();
        string userPwd = passwordInput.text.Trim();

        if (string.IsNullOrEmpty(userName) || string.IsNullOrEmpty(userPwd))
        {
            tipText.text = "账号密码不能为空";
            return;
        }

        // 上锁，禁止再次发起请求
        isRegistering = true;
        StartCoroutine(RegisterRequest(userName, userPwd));
    }

    // 注册网络协程
    private IEnumerator RegisterRequest(string username, string password)
    {
        tipText.text = "注册请求中...";
        string jsonData = $"{{\"Username\":\"{username}\",\"Password\":\"{password}\"}}";
        byte[] postBytes = Encoding.UTF8.GetBytes(jsonData);

        using (UnityWebRequest req = new UnityWebRequest($"{LoginUrl}/register", "POST"))
        {
            req.uploadHandler = new UploadHandlerRaw(postBytes);
            req.downloadHandler = new DownloadHandlerBuffer();
            req.SetRequestHeader("Content-Type", "application/json");

            yield return req.SendWebRequest();

            if (req.result == UnityWebRequest.Result.Success)
            {
                string response = req.downloadHandler.text;
                if (response.Contains("\"success\":true"))
                {
                    tipText.text = "注册成功！";
                }
                else
                {
                    tipText.text = response;
                }
            }
            else
            {
                tipText.text = "网络异常：" + req.error;
            }
        }

        // 请求完全结束，解锁按钮
        isRegistering = false;
    }

    // 登录方法（附带防重复，可选）
    public void OnLoginBtnClick()
    {
        string user = usernameInput.text.Trim();
        string pwd = passwordInput.text.Trim();
        if (string.IsNullOrEmpty(user) || string.IsNullOrEmpty(pwd))
        {
            tipText.text = "账号密码不能为空";
            return;
        }
        StartCoroutine(LoginRequest(user, pwd));
    }

    private IEnumerator LoginRequest(string username, string password)
    {
        tipText.text = "登录请求中...";
        string json = $"{{\"Username\":\"{username}\",\"Password\":\"{password}\"}}";
        byte[] postData = Encoding.UTF8.GetBytes(json);

        using (UnityWebRequest req = new UnityWebRequest($"{LoginUrl}/login", "POST"))
        {
            req.uploadHandler = new UploadHandlerRaw(postData);
            req.downloadHandler = new DownloadHandlerBuffer();
            req.SetRequestHeader("Content-Type", "application/json");
            yield return req.SendWebRequest();

            if (req.result == UnityWebRequest.Result.Success)
            {
                string res = req.downloadHandler.text;
                if (res.Contains("\"success\":true"))
                {
                    tipText.text = "登录成功";
                    SceneManager.LoadScene(targetSceneName);
                }
                else
                {
                    tipText.text = "账号或密码错误";
                }
            }
            else
            {
                tipText.text = "网络请求失败：" + req.error;
            }
        }
    }
}```

### 3. Unity项目需要修改的配置项
1. **后端接口地址配置**
配置文件：`Assets/LoginManager.cs`
本地调试使用`http://localhost:8080`，项目打包部署到服务器时，替换为公网可访问的后端IP/域名地址。
2. **UI绑定配置**
将LoginManager脚本挂载到物体Image上，检视面板绑定3个UI组件：
- inputUsename：用户名输入框
- inputPassword：密码输入框
- tipText：状态提示文本
按钮事件绑定：
- 登录Button绑定脚本方法：`LoginManager.OnLoginClick`
- 注册Button绑定脚本方法：`LoginManager.OnRegisterClick`

## 五、整体联调测试顺序
1. 启动MySQL数据库服务；
2. 打开cmd启动.NET后端服务，保持窗口运行；
3. Unity编辑器打开项目，点击Play运行；
4. 功能测试流程：
   - 空账号/空密码输入：提示账号密码不能为空；
   - 全新账号注册：数据库新增用户数据，提示注册成功；
   - 重复注册同名账号：提示用户名已存在；
   - 正确账号密码登录：提示登录成功，自动跳转游戏界面；
   - 错误账号密码登录：提示账号或密码错误；
   - 关闭后端后登录：提示网络连接失败。

## 六、AI工具使用说明
### 1. 使用工具
豆包AI（字节跳动自研Seed大模型）
### 2. AI协助完成内容
1. 输出整套从零搭建教程，梳理Unity客户端、.NET后端、MySQL数据库三层完整开发流程；
2. 生成后端全套代码：包含跨域配置、登录注册接口、MySQL数据库增查逻辑、请求参数接收模型；
3. 编写Unity纯原生网络脚本，实现JSON格式POST请求、输入校验、场景跳转、异常提示逻辑，全程不使用第三方网络插件；
4. 提供数据库初始化SQL语句、后端项目创建命令、本地部署启动步骤；
5. 结构化生成本README说明文档，清晰区分技术说明、安装、部署、配置、测试模块，满足面试作业交付标准；
6. 梳理通信规范、运行环境、接口定义、跨域配置、数据流转链路的文字说明，全部对应项目内代码文件佐证。
### 3. AI对开发工作的帮助
1. 省去前后端网络交互、MySQL数据库操作底层重复代码编写，快速实现完整登录注册业务；
2. 提前配置后端跨域策略，规避Unity本地访问接口403跨域报错高频问题；
3. 分步式开发教程降低上手难度，三层代码逻辑分层清晰，方便面试讲解；
4. 自动生成标准化交付文档，统一项目说明格式，无需手动整理部署与技术说明内容。