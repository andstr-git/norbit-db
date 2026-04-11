-- Пациент #1000 вылечился от насморка - нужно снять диагноз и установить дату снятия сегодняшним числом

USE [Norbit DB]
GO

UPDATE [dbo].[diagnoses]
   SET [is_removed] = 1
      ,[date_removed] = GETDATE()
 WHERE [policy_number] = 1000
   AND [disease_code] = 'X1'
   AND [is_removed] = 0
GO


