-- Отчёт по всем пациентам: кто сдавал анализы, а кто вообще ни разу

USE [Norbit DB]
GO

SELECT p.[policy_number]
      ,p.[patient_name]
      ,p.[patient_birthdate]
      ,a.[analysis_date]
      ,a.[analysis_name]
      ,a.[analysis_result]
  FROM [dbo].[patients] p
  LEFT JOIN [dbo].[analyses] a
    ON p.[policy_number] = a.[policy_number]
 ORDER BY p.[patient_name], a.[analysis_date]

GO