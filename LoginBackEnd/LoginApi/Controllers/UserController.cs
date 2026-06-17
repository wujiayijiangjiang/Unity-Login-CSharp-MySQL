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
}