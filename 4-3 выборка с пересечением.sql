-- Вывод пациентов с невылеченным плоскостопием любой степени с выводом даты постановки и степени заболевания

USE [Norbit DB]
GO

SELECT p.[policy_number]
      ,p.[patient_name]
      ,p.[patient_gender]
      ,p.[patient_birthdate]
      ,p.[patient_address]
      ,p.[register_date]
      ,d.[disease_code]
      ,d.[date_diagnosing]
      ,dis.[disease_name]
  FROM [dbo].[patients] p
 INNER JOIN [dbo].[diagnoses] d 
    ON p.[policy_number] = d.[policy_number]
 INNER JOIN [dbo].[diseases] dis 
    ON d.[disease_code] = dis.[disease_code]
 WHERE d.[is_removed] = 0 
   AND d.[disease_code] LIKE 'M41.%'
 ORDER BY p.[patient_name]
GO
