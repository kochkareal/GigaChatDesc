# Dtos/Auth

ћодели данных дл€ процесса получени€ токена доступа.

## ‘айлы
- `TokenRequest.cs` Ч тело POST-запроса к `/api/v2/oauth`. —одержит параметр `scope`.
- `TokenResponse.cs` Ч ответ сервера. —одержит `access_token` и `expires_at`.