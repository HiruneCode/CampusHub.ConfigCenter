namespace CampusHub.ConfigCenter.Configuration;

public class TextConfigurationSource : FileConfigurationSource
{
    public override IConfigurationProvider Build(IConfigurationBuilder builder)
    {
        EnsureDefaults(builder);

        return new TextConfigurationProvider(this);
    }
}
