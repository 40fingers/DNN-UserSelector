insert into {databaseOwner}[{objectQualifier}PersonaBarMenu] (
    Identifier, ModuleName, ResourceKey, 
    [Path], ParentId, [Order], 
    AllowHost, [Enabled])
values(
    '40Fingers.Impersonator', 'Impersonate', '40F-Impersonator-Title', 
    '40Fingers.Impersonator', 1, 999, 
    1, 1)


GO