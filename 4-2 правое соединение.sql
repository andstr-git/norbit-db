-- Нахождение всех случаев, когда диагноз в таблице "Диагнозы" оказался снят, хотя не было записи о снятии в осмотрах
-- diagnosis_action: 1 = постановлен, 0 = остаётся в силе (ещё не вылечен), -1 = снят

USE [Norbit DB]
GO

SELECT d.[diagnosis_id]
      ,d.[policy_number]
      ,d.[disease_code]
      ,d.[is_removed]
      ,d.[date_diagnosing]
      ,d.[date_removed]
      ,e.[examination_id]
      ,e.[examination_date]
      ,e.[diagnosis_action]
  FROM [dbo].[examinations] e
 RIGHT JOIN [dbo].[diagnoses] d
    ON e.[diagnosis_id] = d.[diagnosis_id]
   AND e.[diagnosis_action] = -1
 WHERE d.[is_removed] = 1
   AND e.[examination_id] IS NULL
 ORDER BY d.[date_removed] DESC
GO
