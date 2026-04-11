-- Список пациентов-мужчин, родившихся позже 2000 года, с сортировкой от молодого к старшему

USE [Norbit DB]
GO

SELECT [policy_number]
      ,[patient_name]
      ,[patient_gender]
      ,[patient_birthdate]
      ,[patient_address]
      ,[register_date]
  FROM [dbo].[patients]
  WHERE [patient_gender] = 'М'
    AND [patient_birthdate] >= '2000-01-01'
  ORDER BY [patient_birthdate] DESC
GO


