using System;
using System.ComponentModel.DataAnnotations;

namespace RepairDesk.Api.Models;

/// <summary>
/// Класс, описывающий пользователя.
/// </summary>
public class User
{
    /// <summary>
    /// Уникальный идентификатор пользователя.
    /// </summary>
    public Guid Id { get; set; }

    /// <summary>
    /// Уникальный логин пользователя.
    /// </summary>
    public required string Login { get; set; }

    /// <summary>
    /// Хеш пароля пользователя.
    /// </summary>
    public required string PasswordHash { get; set; }

    /// <summary>
    /// Имя пользователя.
    /// </summary>
    public required string FirstName { get; set; }

    /// <summary>
    /// Роль пользователя.
    /// </summary>
    public required UserRole Role { get; set; }
}
