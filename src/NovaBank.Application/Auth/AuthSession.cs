namespace NovaBank.Application.Auth;

// Cookie oturumu açılırken/yenilenirken SecurityStamp yalnız sunucu tarafı claim'e yazılır; JSON cevabına girmez.
public sealed record AuthSession(MeDto Me, Guid SecurityStamp);
